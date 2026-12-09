using Shared.Models.Entities.User;
using Microsoft.EntityFrameworkCore;

namespace Data.Database
{
    public class DartIqContext : DbContext
    {
        public DartIqContext(DbContextOptions<DartIqContext> dbContextOptions) : base(dbContextOptions)
        {
        }

        public DbSet<UserEntity> Users => Set<UserEntity>();
        public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();
        public DbSet<AccountActivationTokenEntity> AccountActivationTokens => Set<AccountActivationTokenEntity>();
        public DbSet<PasswordResetTokenEntity> PasswordResetTokens => Set<PasswordResetTokenEntity>();
        public DbSet<UserProfileEntity> UserProfiles => Set<UserProfileEntity>();
        public DbSet<UserProfilePictureEntity> UserProfilePictures => Set<UserProfilePictureEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<UserEntity>(entity =>
            {
                entity.ToTable("users");
                entity.HasIndex(u => u.Username).IsUnique();
                entity.HasIndex(u => u.Email).IsUnique();
                entity.Ignore(u => u.IsActivated);
            });

            modelBuilder.Entity<RefreshTokenEntity>(entity =>
            {
                entity.ToTable("refresh_tokens");
                entity.HasIndex(t => t.TokenHash).IsUnique();
                entity.HasOne(t => t.User)
                    .WithMany(u => u.RefreshTokens)
                    .HasForeignKey(t => t.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<AccountActivationTokenEntity>(entity =>
            {
                entity.ToTable("account_activation_tokens");
                entity.HasIndex(t => t.TokenHash).IsUnique();
                entity.HasOne(t => t.User)
                    .WithMany(u => u.ActivationTokens)
                    .HasForeignKey(t => t.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserProfileEntity>(entity =>
            {
                entity.ToTable("user_profiles");
                entity.HasIndex(p => p.UserId).IsUnique();
                entity.HasOne(p => p.User)
                    .WithOne(u => u.Profile)
                    .HasForeignKey<UserProfileEntity>(p => p.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserProfilePictureEntity>(entity =>
            {
                entity.ToTable("user_profile_pictures");
                entity.HasIndex(p => p.UserId).IsUnique();
                entity.Property(p => p.Content).HasColumnType("mediumblob"); // bis 16 MB, verarbeitete Bilder sind deutlich kleiner
                entity.HasOne(p => p.User)
                    .WithOne()
                    .HasForeignKey<UserProfilePictureEntity>(p => p.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PasswordResetTokenEntity>(entity =>
            {
                entity.ToTable("password_reset_tokens");
                entity.HasIndex(t => t.TokenHash).IsUnique();
                entity.HasOne(t => t.User)
                    .WithMany(u => u.PasswordResetTokens)
                    .HasForeignKey(t => t.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
