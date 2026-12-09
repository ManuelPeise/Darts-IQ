using Data.Database.Repositories;
using Shared.Interfaces.Data;
using Shared.Interfaces.Data.Repositories;
using Shared.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Data.Database.UnitsOfWork
{
    public class UnitOfWork : IUnitOfWork, IDisposable
    {
        private readonly DartIqContext _context;
        private readonly ICurrentUserProvider _currentUserProvider;
        private IDbContextTransaction? _transaction;

        private IUserRepository? _users;
        private IRefreshTokenRepository? _refreshTokens;
        private IAccountActivationTokenRepository? _activationTokens;
        private IPasswordResetTokenRepository? _passwordResetTokens;
        private IUserProfileRepository? _profiles;
        private IUserProfilePictureRepository? _profilePictures;

        public UnitOfWork(DartIqContext context, ICurrentUserProvider currentUserProvider)
        {
            _context = context;
            _currentUserProvider = currentUserProvider;
        }

        public IUserRepository Users => _users ??= new UserRepository(_context);
        public IRefreshTokenRepository RefreshTokens => _refreshTokens ??= new RefreshTokenRepository(_context);
        public IAccountActivationTokenRepository ActivationTokens => _activationTokens ??= new AccountActivationTokenRepository(_context);
        public IPasswordResetTokenRepository PasswordResetTokens => _passwordResetTokens ??= new PasswordResetTokenRepository(_context);
        public IUserProfileRepository Profiles => _profiles ??= new UserProfileRepository(_context);
        public IUserProfilePictureRepository ProfilePictures => _profilePictures ??= new UserProfilePictureRepository(_context);

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            ApplyAuditInformation();
            return _context.SaveChangesAsync(ct);
        }

        public async Task BeginTransactionAsync(CancellationToken ct = default)
        {
            if (_transaction != null)
            {
                throw new InvalidOperationException("Es läuft bereits eine Transaktion.");
            }

            _transaction = await _context.Database.BeginTransactionAsync(ct);
        }

        public async Task CommitTransactionAsync(CancellationToken ct = default)
        {
            if (_transaction == null)
            {
                throw new InvalidOperationException("Es läuft keine Transaktion.");
            }

            try
            {
                await SaveChangesAsync(ct);
                await _transaction.CommitAsync(ct);
            }
            catch
            {
                await _transaction.RollbackAsync(ct);
                throw;
            }
            finally
            {
                await DisposeTransactionAsync();
            }
        }

        public async Task RollbackTransactionAsync(CancellationToken ct = default)
        {
            if (_transaction == null)
            {
                return;
            }

            await _transaction.RollbackAsync(ct);
            await DisposeTransactionAsync();
        }

        /// <summary>Synchrones Aufräumen, falls der DI-Scope synchron beendet wird.</summary>
        public void Dispose()
        {
            _transaction?.Dispose();
            _transaction = null;
            GC.SuppressFinalize(this);
        }

        public async ValueTask DisposeAsync()
        {
            await DisposeTransactionAsync();
            GC.SuppressFinalize(this);
        }

        private async Task DisposeTransactionAsync()
        {
            if (_transaction != null)
            {
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }

        private void ApplyAuditInformation()
        {
            var now = DateTime.UtcNow;
            var userName = _currentUserProvider.CurrentUserName;

            foreach (var entry in _context.ChangeTracker.Entries<AEntityBase>())
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        entry.Entity.CreatedAt = now;
                        entry.Entity.CreatedBy = userName;
                        break;
                    case EntityState.Modified:
                        entry.Entity.UpdatedAt = now;
                        entry.Entity.UpdatedBy = userName;
                        entry.Property(e => e.CreatedAt).IsModified = false;
                        entry.Property(e => e.CreatedBy).IsModified = false;
                        break;
                }
            }
        }
    }
}
