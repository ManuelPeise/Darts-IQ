namespace Shared.Enums
{
    public enum OnlineErrorTypeEnum
    {
        MatchNotFound,
        InvitationNotFound,
        UserNotFound,
        InvalidSetup,

        /// <summary>Platz schon vergeben, Spiel gestartet oder abgebrochen.</summary>
        MatchNotOpen,

        /// <summary>Aktion ist für diesen Benutzer nicht erlaubt (z. B. eigenem Spiel beitreten).</summary>
        NotAllowed
    }
}
