using System.ComponentModel.DataAnnotations;
using Shared.Enums;

namespace Shared.Models.External.Game
{
    public class AnnouncementDto
    {
        /// <summary>Fortlaufend je Spiel.</summary>
        public int Sequence { get; set; }
        public AnnouncementKindEnum Kind { get; set; }

        /// <summary>Englisch, fertig zum Sprechen.</summary>
        public string Text { get; set; } = null!;
    }

    /// <summary>Neue Ansagen für den anfragenden Sprecher. Zu alte und die des anderen Sprechers fehlen.</summary>
    public class AnnouncementsDto
    {
        /// <summary>Spiel, zu dem die Ansagen gehören; leer = am Board ist keines geöffnet.</summary>
        public long? GameId { get; set; }

        /// <summary>Bei der nächsten Anfrage als <c>after</c> mitschicken.</summary>
        public int Cursor { get; set; }

        public IReadOnlyList<AnnouncementDto> Items { get; set; } = [];
    }

    public class InputModeRequest
    {
        [Required, EnumDataType(typeof(GameInputModeEnum))]
        public GameInputModeEnum? InputMode { get; set; }
    }
}
