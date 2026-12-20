namespace Shared.Enums
{
    /// <summary>Wie die Darts in das Spiel kommen – und damit, wer ansagt.</summary>
    public enum GameInputModeEnum
    {
        /// <summary>Eingabe in der Web-App: Der Browser sagt an, Darts der Kamera zählen nicht.</summary>
        Manual = 0,

        /// <summary>Kamera am Board: Nur die App sagt an. Nachträge am Board bleiben möglich.</summary>
        Automatic = 1
    }
}
