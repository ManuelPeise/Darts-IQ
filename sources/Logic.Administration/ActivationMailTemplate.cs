using System.Net;
using Shared.Models.Internal.Mail;

namespace Logic.Administration
{
    internal static class ActivationMailTemplate
    {
        public static EmailMessage Create(string email, string username, string activationLink, int validHours)
        {
            var name = WebUtility.HtmlEncode(username);
            var link = WebUtility.HtmlEncode(activationLink);

            var html = $"""
                <p>Hallo {name},</p>
                <p>willkommen bei Darts-IQ! Bitte aktiviere deinen Account über den folgenden Link:</p>
                <p><a href="{link}">Account aktivieren</a></p>
                <p>Der Link ist {validHours} Stunden gültig. Falls du dich nicht registriert hast, kannst du diese E-Mail ignorieren.</p>
                <p>Dein Darts-IQ-Team</p>
                """;

            var text = $"""
                Hallo {username},

                willkommen bei Darts-IQ! Bitte aktiviere deinen Account über diesen Link:
                {activationLink}

                Der Link ist {validHours} Stunden gültig. Falls du dich nicht registriert hast, kannst du diese E-Mail ignorieren.

                Dein Darts-IQ-Team
                """;

            return new EmailMessage(email, "Darts-IQ: Account aktivieren", html, text, username);
        }
    }
}
