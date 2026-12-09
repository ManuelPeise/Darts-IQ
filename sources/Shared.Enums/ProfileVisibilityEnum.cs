namespace Shared.Enums
{
    /// <summary>Wer das Profil eines Spielers sehen darf. Standard: <see cref="Members"/> (Privacy by Default, Art. 25 DSGVO).</summary>
    public enum ProfileVisibilityEnum
    {
        /// <summary>Nur der Spieler selbst.</summary>
        Private = 0,

        /// <summary>Angemeldete Spieler (Anzeigename + freigegebene Felder).</summary>
        Members = 1,

        /// <summary>Alle, auch nicht angemeldete Besucher.</summary>
        Public = 2
    }
}
