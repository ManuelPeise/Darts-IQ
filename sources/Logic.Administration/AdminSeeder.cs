using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Administration;
using Shared.Models.Entities.User;
using Shared.Models.Internal.Admin;

namespace Logic.Administration
{
    public class AdminSeeder : IAdminSeeder
    {
        private const int MinPasswordLength = 12;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordHasher<UserEntity> _passwordHasher;
        private readonly AdminSeedSettings _settings;
        private readonly ILogger<AdminSeeder> _logger;

        public AdminSeeder(
            IUnitOfWork unitOfWork,
            IPasswordHasher<UserEntity> passwordHasher,
            IOptions<AdminSeedSettings> settings,
            ILogger<AdminSeeder> logger)
        {
            _unitOfWork = unitOfWork;
            _passwordHasher = passwordHasher;
            _settings = settings.Value;
            _logger = logger;
        }

        public async Task SeedAsync(CancellationToken ct = default)
        {
            if (await _unitOfWork.Users.CountActiveWithRoleAsync(UserRoleEnum.Admin, ct) > 0)
            {
                return;
            }

            if (!_settings.IsConfigured)
            {
                _logger.LogWarning("Es gibt keinen aktiven Administrator und \"AdminSeed\" ist nicht konfiguriert.");
                return;
            }

            if (_settings.Password!.Length < MinPasswordLength)
            {
                _logger.LogError("AdminSeed:Password ist zu kurz (mindestens {Length} Zeichen). Kein Admin angelegt.", MinPasswordLength);
                return;
            }

            var username = _settings.Username!.Trim();
            var email = _settings.Email!.Trim().ToLowerInvariant();

            // Existiert der Benutzer schon (z. B. selbst registriert), wird er zum Admin befördert.
            var user = await _unitOfWork.Users.GetByEmailAsync(email, ct)
                       ?? await _unitOfWork.Users.GetByUsernameAsync(username, ct);

            if (user == null)
            {
                user = new UserEntity
                {
                    Username = username,
                    Email = email,
                    Profile = new UserProfileEntity { DisplayName = username }
                };
                user.PasswordHash = _passwordHasher.HashPassword(user, _settings.Password);
                await _unitOfWork.Users.AddAsync(user, ct);
            }

            user.Roles |= UserRoleEnum.User | UserRoleEnum.Admin;
            user.IsActive = true;
            user.ActivatedAt ??= DateTime.UtcNow;

            await _unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation("Administrator {Username} wurde angelegt bzw. befördert.", user.Username);
        }
    }
}
