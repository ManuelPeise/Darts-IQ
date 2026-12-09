namespace Shared.Models.External.Admin
{
    public class AdminUserDto
    {
        public long Id { get; set; }
        public string Username { get; set; } = null!;
        public string Email { get; set; } = null!;
        public IReadOnlyList<string> Roles { get; set; } = [];

        /// <summary>false = gesperrt.</summary>
        public bool IsActive { get; set; }

        /// <summary>E-Mail-Adresse bestätigt.</summary>
        public bool IsActivated { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }
}
