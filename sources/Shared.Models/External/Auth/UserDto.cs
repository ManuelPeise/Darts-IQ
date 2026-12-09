namespace Shared.Models.External.Auth
{
    public class UserDto
    {
        public long Id { get; set; }
        public string Username { get; set; } = null!;
        public string Email { get; set; } = null!;
        public IReadOnlyList<string> Roles { get; set; } = [];
    }
}
