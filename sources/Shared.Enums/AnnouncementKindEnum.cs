namespace Shared.Enums
{
    public enum AnnouncementKindEnum
    {
        GameStart = 0,
        ThrowFirst = 1,

        /// <summary>Nächster Spieler. Entfällt beim Sprechen, wenn schon eine neuere Ansage wartet.</summary>
        PlayerCall = 2,
        Score = 3,
        Bust = 4,
        LegWon = 5,
        MatchWon = 6
    }
}
