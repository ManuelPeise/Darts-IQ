using System.Net;
using Shared.Models.Internal.Mail;

namespace Logic.Administration
{
    internal static class PasswordResetMailTemplate
    {
        public static EmailMessage Create(string email, string username, string resetLink, int validMinutes)
        {
            var name = WebUtility.HtmlEncode(username);
            var link = WebUtility.HtmlEncode(resetLink);

            var html = $"""
                <p>Hallo {name},</p>
                <p>für deinen Darts-IQ-Account wurde ein neues Passwort angefordert. Über den folgenden Link kannst du es festlegen:</p>
                <p><a href="{link}">Passwort zurücksetzen</a></p>
                <p>Der Link ist {validMinutes} Minuten gültig und kann nur einmal verwendet werden.
                Falls du das nicht angefordert hast, kannst du diese E-Mail ignorieren – dein Passwort bleibt unverändert.</p>
                <p>Dein Darts-IQ-Team</p>
                """;

            var text = $"""
                Hallo {username},

                für deinen Darts-IQ-Account wurde ein neues Passwort angefordert. Über diesen Link kannst du es festlegen:
                {resetLink}

                Der Link ist {validMinutes} Minuten gültig und kann nur einmal verwendet werden.
                Falls du das nicht angefordert hast, kannst du diese E-Mail ignorieren – dein Passwort bleibt unverändert.

                Dein Darts-IQ-Team
                """;

            return new EmailMessage(email, "Darts-IQ: Passwort zurücksetzen", html, text, username);
        }
    }
}
