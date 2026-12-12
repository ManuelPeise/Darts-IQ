using System.ComponentModel.DataAnnotations;

namespace Shared.Models.External.Bot
{
    public class CreateBotRequest
    {
        [Required, StringLength(50, MinimumLength = 2)]
        public string Name { get; set; } = null!;

        /// <summary>System-Bot als Vorlage (Skill und Grundtyp), z. B. "scorer".</summary>
        [Required, StringLength(50)]
        public string BaseBotKey { get; set; } = null!;

        /// <summary>Persönlichkeit; ohne Angabe die der Vorlage (sofern im Budget).</summary>
        public BotPersonalityDto? Personality { get; set; }
    }

    public class UpdateBotRequest
    {
        [Required, StringLength(50, MinimumLength = 2)]
        public string Name { get; set; } = null!;

        [Required]
        public BotPersonalityDto Personality { get; set; } = null!;
    }
}
