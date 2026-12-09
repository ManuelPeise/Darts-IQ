using Shared.Models.External.Account;
using Shared.Models.External.Auth;

namespace Shared.Interfaces.Logic.Administration
{
    public interface IAccountLogic
    {
        /// <summary>Legt einen noch nicht aktivierten Account an und sendet die Aktivierungs-E-Mail.</summary>
        Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default);

        /// <summary>Aktiviert den Account über den Token aus der E-Mail.</summary>
        Task ActivateAsync(string token, CancellationToken ct = default);

        /// <summary>Sendet eine neue Aktivierungs-E-Mail. Verrät nicht, ob die Adresse existiert.</summary>
        Task ResendActivationAsync(string email, CancellationToken ct = default);

        /// <summary>Ändert das Passwort des angemeldeten Benutzers und meldet alle Sitzungen ab.</summary>
        Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct = default);

        /// <summary>Sendet einen Link zum Zurücksetzen des Passworts. Verrät nicht, ob die Adresse existiert.</summary>
        Task RequestPasswordResetAsync(string email, CancellationToken ct = default);

        /// <summary>Setzt das Passwort über den Token aus der E-Mail und meldet alle Sitzungen ab.</summary>
        Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
    }
}
