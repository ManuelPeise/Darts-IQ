using Shared.Enums;

namespace Shared.Models.Internal.Game
{
    public sealed record Announcement(AnnouncementKindEnum Kind, string Text);
}
