using Shared.Enums;

namespace Shared.Interfaces.Logic.Administration
{
    /// <summary>Prüft, ob ein Betrachter ein freigegebenes Profilfeld eines Benutzers sehen darf.</summary>
    public interface IProfileAccessChecker
    {
        /// <summary>Der Benutzer selbst darf immer; andere nur bei sichtbarem Profil und freigegebenem Feld.</summary>
        Task<bool> CanSeeFieldAsync(long targetUserId, long? viewerUserId, ProfileFieldEnum field, CancellationToken ct = default);
    }
}
