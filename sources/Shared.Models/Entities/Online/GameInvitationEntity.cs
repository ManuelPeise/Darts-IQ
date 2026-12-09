using Shared.Enums;
using Shared.Models.Entities.User;

namespace Shared.Models.Entities.Online
{
    public class GameInvitationEntity : AEntityBase
    {
        public long MatchId { get; set; }
        public OnlineMatchEntity Match { get; set; } = null!;

        public long FromUserId { get; set; }
        public UserEntity FromUser { get; set; } = null!;

        public long ToUserId { get; set; }
        public UserEntity ToUser { get; set; } = null!;

        public InvitationStatusEnum Status { get; set; } = InvitationStatusEnum.Pending;

        public DateTime ExpiresAt { get; set; }
        public DateTime? RespondedAt { get; set; }

        /// <summary>Offen und noch nicht abgelaufen.</summary>
        public bool IsPendingAt(DateTime now) => Status == InvitationStatusEnum.Pending && ExpiresAt > now;
    }
}
