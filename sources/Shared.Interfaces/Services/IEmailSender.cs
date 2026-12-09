using Shared.Models.Internal.Mail;

namespace Shared.Interfaces.Services
{
    public interface IEmailSender
    {
        Task SendAsync(EmailMessage message, CancellationToken ct = default);
    }
}
