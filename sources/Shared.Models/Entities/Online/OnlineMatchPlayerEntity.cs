using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Online
{
    public class OnlineMatchPlayerEntity : AEntityBase
    {
        public long MatchId { get; set; }
        public OnlineMatchEntity Match { get; set; } = null!;

        public long UserId { get; set; }
        public UserEntity User { get; set; } = null!;

        /// <summary>Reihenfolge des Beitritts (0 = Gastgeber).</summary>
        public int Order { get; set; }
    }
}
