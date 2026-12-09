namespace Shared.Enums
{
    public enum GameErrorTypeEnum
    {
        GameNotFound,
        InvalidSetup,
        ParticipantNotFound,
        NotBotTurn,

        /// <summary>Online: Dart, Undo oder Aufgabe eines anderen Spielers.</summary>
        NotAllowed,

        /// <summary>Spiel ist bereits beendet (z. B. durch Aufgabe).</summary>
        GameOver
    }
}
