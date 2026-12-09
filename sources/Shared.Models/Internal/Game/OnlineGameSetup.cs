using Shared.Enums;
using Shared.Models.External.Game;

namespace Shared.Models.Internal.Game
{
    /// <summary>Daten, mit denen Logic.Online ein Online-Spiel bei Logic.Game anlegt.</summary>
    public sealed record OnlineGameSetup(
        long HostUserId,
        GameModeEnum Mode,
        X01SettingsDto? X01,
        CricketSettingsDto? Cricket,
        IReadOnlyList<long> UserIdsInOrder,
        int StartingParticipantIndex);
}
