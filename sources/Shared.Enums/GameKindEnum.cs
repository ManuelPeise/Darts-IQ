namespace Shared.Enums
{
    /// <summary>
    /// Bereich eines Spiels. Wer welche Darts eingibt, hängt nicht vom Bereich ab, sondern vom Teilnehmer
    /// (siehe docs/play-concept.md): jeder Spieler seine eigenen, Gäste und Bots der Ersteller.
    /// </summary>
    public enum GameKindEnum
    {
        /// <summary>Wettkampf ("Spielen"): X01, Cricket, Around the Clock – auch mit eingeladenen Mitspielern.</summary>
        Match = 0,

        // 1 war "Online" – zusammengeführt mit Match (Migration UnifyGameKinds).

        /// <summary>Übungen: X01 allein, Around the Clock, Bob's 27, Segment-Training.</summary>
        Training = 2
    }
}
