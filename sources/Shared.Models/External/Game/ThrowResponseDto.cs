using Shared.Enums;

namespace Shared.Models.External.Game
{
    public class ThrowResponseDto
    {
        public ThrowStatusEnum Status { get; set; }
        public ThrowRejectReasonEnum? RejectReason { get; set; }

        /// <summary>Betroffener Dart (geworfen, zurückgenommen oder wiederhergestellt).</summary>
        public DartDto? Dart { get; set; }

        /// <summary>Aktueller Spielstand – auch bei Ablehnung oder Konflikt.</summary>
        public GameStateDto State { get; set; } = null!;
    }
}
