namespace Shared.Models.Internal.Mail
{
    public record EmailMessage(string To, string Subject, string HtmlBody, string TextBody, string? ToName = null);
}
