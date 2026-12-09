using System.ComponentModel.DataAnnotations;

namespace Logic.Shared.Storage
{
    /// <summary>Konfiguration des S3-kompatiblen Objektspeichers (AWS S3, Cloudflare R2, Hetzner, SeaweedFS, ...).</summary>
    public class StorageSettings
    {
        public const string SectionName = "Storage";

        /// <summary>Endpunkt, z. B. http://localhost:8333 (SeaweedFS). Leer = AWS S3 der angegebenen Region.</summary>
        public string? ServiceUrl { get; set; }

        [Required]
        public string Region { get; set; } = "us-east-1";

        [Required]
        public string AccessKey { get; set; } = null!;

        [Required]
        public string SecretKey { get; set; } = null!;

        [Required]
        public string BucketName { get; set; } = null!;

        /// <summary>Pfad-Stil (http://host/bucket/key) – für die meisten S3-kompatiblen Server nötig.</summary>
        public bool ForcePathStyle { get; set; } = true;

        /// <summary>Bucket beim Start anlegen, falls er fehlt (nur Dev).</summary>
        public bool CreateBucketIfMissing { get; set; }
    }
}
