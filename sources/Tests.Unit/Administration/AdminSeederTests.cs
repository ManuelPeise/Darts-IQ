using Logic.Administration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Models.Entities.User;
using Tests.Unit.TestHelpers;
using Shared.Models.Internal.Admin;

namespace Tests.Unit.Administration
{
    public class AdminSeederTests
    {
        private readonly FakeUnitOfWork _uow = new();

        private AdminSeeder CreateSut(string? username = "admin", string? email = "Admin@Darts-IQ.local", string? password = "Admin!Dev12345")
            => new(_uow.UnitOfWork, TestUsers.Hasher,
                Options.Create(new AdminSeedSettings { Username = username, Email = email, Password = password }),
                NullLogger<AdminSeeder>.Instance);

        [Fact]
        public async Task Seed_AdminExists_DoesNothing()
        {
            _uow.Users.CountActiveWithRoleAsync(UserRoleEnum.Admin, Arg.Any<CancellationToken>()).Returns(1);

            await CreateSut().SeedAsync();

            await _uow.Users.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
            await _uow.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Seed_NotConfigured_DoesNothing()
        {
            await CreateSut(password: null).SeedAsync();

            await _uow.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Seed_PasswordTooShort_DoesNothing()
        {
            await CreateSut(password: "kurz").SeedAsync();

            await _uow.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Seed_NoAdmin_CreatesActivatedAdminWithProfile()
        {
            UserEntity? created = null;
            await _uow.Users.AddAsync(Arg.Do<UserEntity>(u => created = u), Arg.Any<CancellationToken>());

            await CreateSut().SeedAsync();

            Assert.NotNull(created);
            Assert.Equal("admin", created!.Username);
            Assert.Equal("admin@darts-iq.local", created.Email);
            Assert.Equal(UserRoleEnum.User | UserRoleEnum.Admin, created.Roles);
            Assert.True(created.IsActivated);
            Assert.NotNull(created.Profile);
        }

        [Fact]
        public async Task Seed_ExistingUser_IsPromoted()
        {
            var user = TestUsers.Create(id: 3, activated: false);
            _uow.Users.GetByEmailAsync("admin@darts-iq.local", Arg.Any<CancellationToken>()).Returns(user);

            await CreateSut().SeedAsync();

            Assert.True(user.Roles.HasFlag(UserRoleEnum.Admin));
            Assert.True(user.IsActivated);
            await _uow.Users.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        }
    }
}
