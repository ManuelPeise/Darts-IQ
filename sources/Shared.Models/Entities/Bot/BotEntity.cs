using System.ComponentModel.DataAnnotations;
using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Bot
{
    /// <summary>
    /// Eigener Bot eines Spielers. System-Bots stehen nicht in der Datenbank (Katalog im Code).
    /// Das Profil (Skill, Persönlichkeit) liegt versioniert als JSON vor; Spiele speichern einen Schnappschuss.
    /// </summary>
    public class BotEntity : AEntityBase
    {
        public long OwnerUserId { get; set; }
        public UserEntity OwnerUser { get; set; } = null!;

        [MaxLength(50)]
        public string Name { get; set; } = null!;

        /// <summary>Schlüssel des System-Bots, von dem die Startwerte stammen (z. B. "scorer").</summary>
        [MaxLength(50)]
        public string BaseBotKey { get; set; } = null!;

        /// <summary>Profil als JSON (siehe BotProfileJson).</summary>
        public string ProfileJson { get; set; } = null!;

        /// <summary>Steigt bei jeder Änderung des Profils (Bearbeiten, später Lernen).</summary>
        public int ProfileVersion { get; set; } = 1;
    }
}
