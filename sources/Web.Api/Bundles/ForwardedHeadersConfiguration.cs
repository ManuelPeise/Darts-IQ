using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Web.Api.Bundles
{
    /// <summary>
    /// Betrieb hinter einem Reverse Proxy (nginx im Docker-Setup): Client-IP und Schema aus
    /// X-Forwarded-For / X-Forwarded-Proto übernehmen – aber nur von vertrauenswürdigen Proxys.
    /// Ohne Konfiguration gilt nur Loopback als vertrauenswürdig (ASP.NET-Standard).
    /// </summary>
    public static class ForwardedHeadersConfiguration
    {
        public const string SectionName = "ForwardedHeaders";

        public sealed class Settings
        {
            /// <summary>Einzelne Proxy-Adressen, z. B. "10.0.0.5".</summary>
            public string[] KnownProxies { get; set; } = [];

            /// <summary>Netze in CIDR-Schreibweise, z. B. "172.28.0.0/24" (Docker-Netz).</summary>
            public string[] KnownNetworks { get; set; } = [];
        }

        public static void AddForwardedHeadersSupport(this IServiceCollection services, IConfiguration configuration)
        {
            var settings = configuration.GetSection(SectionName).Get<Settings>() ?? new Settings();

            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                // Nur den letzten Eintrag auswerten (den unser Proxy anhängt) – vom Client mitgeschickte
                // X-Forwarded-For-Werte davor werden so nicht als Client-IP übernommen.
                options.ForwardLimit = 1;

                foreach (var proxy in settings.KnownProxies)
                {
                    if (!IPAddress.TryParse(proxy, out var address))
                    {
                        throw new InvalidOperationException($"{SectionName}:KnownProxies enthält keine gültige IP-Adresse: \"{proxy}\".");
                    }
                    options.KnownProxies.Add(address);
                }

                foreach (var network in settings.KnownNetworks)
                {
                    if (!System.Net.IPNetwork.TryParse(network, out var parsed))
                    {
                        throw new InvalidOperationException($"{SectionName}:KnownNetworks enthält kein gültiges Netz (CIDR): \"{network}\".");
                    }
                    options.KnownIPNetworks.Add(parsed);
                }
            });
        }
    }
}
