namespace Shared.Enums
{
    public enum InvitationStatusEnum
    {
        Pending = 0,
        Accepted = 1,
        Declined = 2,

        /// <summary>Gastgeber hat das Spiel abgebrochen oder jemand anderes hat den Platz eingenommen.</summary>
        Cancelled = 3,

        /// <summary>Nicht rechtzeitig angenommen (wird beim Lesen berechnet, nicht per Hintergrundjob gesetzt).</summary>
        Expired = 4
    }
}
