using Shared.Models.Entities.Game;
using Shared.Models.Entities.Online;
using Shared.Models.Entities.Bot;
using Shared.Models.Entities.Device;
using Shared.Models.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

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
        public DbSet<GameEntity> Games => Set<GameEntity>();
        public DbSet<GameParticipantEntity> GameParticipants => Set<GameParticipantEntity>();
        public DbSet<GameDartEntity> GameDarts => Set<GameDartEntity>();
        public DbSet<PlayerLegStatsEntity> PlayerLegStats => Set<PlayerLegStatsEntity>();
        public DbSet<OnlineMatchEntity> OnlineMatches => Set<OnlineMatchEntity>();
        public DbSet<OnlineMatchPlayerEntity> OnlineMatchPlayers => Set<OnlineMatchPlayerEntity>();
        public DbSet<GameInvitationEntity> GameInvitations => Set<GameInvitationEntity>();
        public DbSet<InputDeviceEntity> InputDevices => Set<InputDeviceEntity>();
        public DbSet<BotEntity> Bots => Set<BotEntity>();
        public DbSet<BotHistoryEntity> BotHistory => Set<BotHistoryEntity>();
        public DbSet<InputDeviceSessionEntity> InputDeviceSessions => Set<InputDeviceSessionEntity>();
        public DbSet<DevicePairingCodeEntity> DevicePairingCodes => Set<DevicePairingCodeEntity>();
        public DbSet<BoardSensorEntity> BoardSensors => Set<BoardSensorEntity>();
        public DbSet<SensorPairingCodeEntity> SensorPairingCodes => Set<SensorPairingCodeEntity>();
        public DbSet<BoardVisitEntity> BoardVisits => Set<BoardVisitEntity>();
        public DbSet<DartDetectionEntity> DartDetections => Set<DartDetectionEntity>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            base.ConfigureConventions(configurationBuilder);

            // MySql.EntityFrameworkCore liest DATE-Spalten als DateTime und kann sie nicht direkt
            // in DateOnly umwandeln (InvalidCastException). Daher über DateTime konvertieren;
            // die Spalte bleibt vom Typ "date", eine Migration ist nicht nötig.
            configurationBuilder.Properties<DateOnly>()
                .HaveConversion<DateOnlyToDateTimeConverter>()
                .HaveColumnType("date");
        }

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

            modelBuilder.Entity<BotEntity>(entity =>
            {
                entity.ToTable("bots");
                entity.HasIndex(b => b.OwnerUserId);
                entity.HasOne(b => b.OwnerUser)
                    .WithMany()
                    .HasForeignKey(b => b.OwnerUserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<BotHistoryEntity>(entity =>
            {
                entity.ToTable("bot_history");
                entity.HasIndex(h => new { h.BotId, h.GameId }).IsUnique();
                entity.HasOne(h => h.Bot)
                    .WithMany()
                    .HasForeignKey(h => h.BotId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<InputDeviceEntity>(entity =>
            {
                entity.ToTable("input_devices");
                entity.HasIndex(d => d.TokenHash).IsUnique();
                entity.HasIndex(d => d.OwnerUserId);
                entity.HasOne(d => d.OwnerUser)
                    .WithMany()
                    .HasForeignKey(d => d.OwnerUserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<InputDeviceSessionEntity>(entity =>
            {
                entity.ToTable("input_device_sessions");
                entity.HasIndex(s => new { s.DeviceId, s.EndedAt });
                entity.HasIndex(s => new { s.UserId, s.EndedAt });
                entity.HasOne(s => s.Device)
                    .WithMany(d => d.Sessions)
                    .HasForeignKey(s => s.DeviceId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(s => s.User)
                    .WithMany()
                    .HasForeignKey(s => s.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<DevicePairingCodeEntity>(entity =>
            {
                entity.ToTable("device_pairing_codes");
                entity.HasIndex(c => c.CodeHash).IsUnique();
                entity.HasOne(c => c.Device)
                    .WithMany()
                    .HasForeignKey(c => c.DeviceId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<BoardSensorEntity>(entity =>
            {
                entity.ToTable("board_sensors");
                entity.HasIndex(s => s.TokenHash).IsUnique();
                // Höchstens eine Kamera je Board.
                entity.HasIndex(s => s.DeviceId).IsUnique();
                entity.HasOne(s => s.Device)
                    .WithMany()
                    .HasForeignKey(s => s.DeviceId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<SensorPairingCodeEntity>(entity =>
            {
                entity.ToTable("sensor_pairing_codes");
                entity.HasIndex(c => c.CodeHash).IsUnique();
                entity.HasOne(c => c.Device)
                    .WithMany()
                    .HasForeignKey(c => c.DeviceId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<BoardVisitEntity>(entity =>
            {
                entity.ToTable("board_visits");
                entity.Property(v => v.Version).IsConcurrencyToken();
                entity.HasIndex(v => new { v.DeviceId, v.RoundId }).IsUnique();
                entity.HasIndex(v => new { v.GameId, v.Status });
                entity.HasOne(v => v.Device)
                    .WithMany()
                    .HasForeignKey(v => v.DeviceId)
                    .OnDelete(DeleteBehavior.SetNull);
                entity.HasOne<GameEntity>()
                    .WithMany()
                    .HasForeignKey(v => v.GameId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<DartDetectionEntity>(entity =>
            {
                entity.ToTable("dart_detections");
                entity.Ignore(d => d.IsEffective);
                entity.HasIndex(d => d.ThrowId).IsUnique();
                // Verknüpfung zu game_darts für Heatmap und Streuung.
                entity.HasIndex(d => d.BookedThrowId);
                entity.HasOne(d => d.Visit)
                    .WithMany(v => v.Detections)
                    .HasForeignKey(d => d.VisitId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<OnlineMatchEntity>(entity =>
            {
                entity.ToTable("online_matches");
                entity.Property(m => m.Version).IsConcurrencyToken();
                entity.HasIndex(m => new { m.Status, m.IsPublic });
                entity.HasIndex(m => m.GameId).IsUnique();
                entity.HasOne(m => m.HostUser)
                    .WithMany()
                    .HasForeignKey(m => m.HostUserId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(m => m.Game)
                    .WithMany()
                    .HasForeignKey(m => m.GameId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<OnlineMatchPlayerEntity>(entity =>
            {
                entity.ToTable("online_match_players");
                entity.HasIndex(p => new { p.MatchId, p.UserId }).IsUnique();
                entity.HasIndex(p => new { p.MatchId, p.Order }).IsUnique();
                entity.HasOne(p => p.Match)
                    .WithMany(m => m.Players)
                    .HasForeignKey(p => p.MatchId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(p => p.User)
                    .WithMany()
                    .HasForeignKey(p => p.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<GameInvitationEntity>(entity =>
            {
                entity.ToTable("game_invitations");
                entity.HasIndex(i => new { i.ToUserId, i.Status });
                entity.HasOne(i => i.Match)
                    .WithMany(m => m.Invitations)
                    .HasForeignKey(i => i.MatchId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(i => i.FromUser)
                    .WithMany()
                    .HasForeignKey(i => i.FromUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(i => i.ToUser)
                    .WithMany()
                    .HasForeignKey(i => i.ToUserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<GameEntity>(entity =>
            {
                entity.ToTable("games");
                entity.Property(g => g.Version).IsConcurrencyToken();
                entity.HasIndex(g => g.CreatedByUserId);
                entity.HasOne(g => g.CreatedByUser)
                    .WithMany()
                    .HasForeignKey(g => g.CreatedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(g => g.CreatedByDeviceId);
                entity.HasOne(g => g.CreatedByDevice)
                    .WithMany()
                    .HasForeignKey(g => g.CreatedByDeviceId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<GameParticipantEntity>(entity =>
            {
                entity.ToTable("game_participants");
                // Gelöschte eigene Bots: Spiele bleiben (Name/Profil stehen im Schnappschuss).
                entity.HasIndex(p => p.BotId);
                entity.HasOne(p => p.Bot)
                    .WithMany()
                    .HasForeignKey(p => p.BotId)
                    .OnDelete(DeleteBehavior.SetNull);
                entity.HasIndex(p => new { p.GameId, p.Order }).IsUnique();
                entity.HasIndex(p => p.UserId);
                entity.HasOne(p => p.Game)
                    .WithMany(g => g.Participants)
                    .HasForeignKey(p => p.GameId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(p => p.User)
                    .WithMany()
                    .HasForeignKey(p => p.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<GameDartEntity>(entity =>
            {
                entity.ToTable("game_darts");
                // Robustheit: keine doppelten oder lückenhaft parallel vergebenen Würfe.
                entity.HasIndex(d => new { d.GameId, d.Sequence }).IsUnique();
                entity.HasIndex(d => new { d.GameId, d.ThrowId }).IsUnique();
                entity.HasOne(d => d.Game)
                    .WithMany(g => g.Darts)
                    .HasForeignKey(d => d.GameId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<GameAnnouncementEntity>(entity =>
            {
                entity.ToTable("game_announcements");
                // Keine Ansage doppelt, auch nicht bei parallelem Zugriff.
                entity.HasIndex(a => new { a.GameId, a.Sequence }).IsUnique();
                entity.HasOne(a => a.Game)
                    .WithMany(g => g.Announcements)
                    .HasForeignKey(a => a.GameId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PlayerLegStatsEntity>(entity =>
            {
                entity.ToTable("player_leg_stats");
                entity.HasIndex(s => new { s.GameId, s.ParticipantId, s.LegNumber }).IsUnique();
                entity.HasIndex(s => s.UserId);
                entity.HasOne(s => s.Game)
                    .WithMany()
                    .HasForeignKey(s => s.GameId)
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
