namespace Shared.Enums
{
    public enum ParticipantTypeEnum
    {
        /// <summary>Registrierter Benutzer – Statistiken werden gespeichert.</summary>
        User = 0,

        /// <summary>Gast ohne Konto – keine dauerhaften Statistiken.</summary>
        Guest = 1,

        /// <summary>Computer-Gegner.</summary>
        Bot = 2
    }
}
