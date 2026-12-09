namespace Shared.Enums
{
    public enum ThrowStatusEnum
    {
        /// <summary>Änderung übernommen.</summary>
        Accepted = 0,

        /// <summary>Wurf mit dieser ThrowId wurde bereits erfasst – nichts geändert.</summary>
        Duplicate = 1,

        /// <summary>Fachlich abgelehnt (siehe Grund).</summary>
        Rejected = 2,

        /// <summary>Erwartete Version passt nicht zum aktuellen Stand (paralleler Zugriff).</summary>
        Conflict = 3
    }
}
