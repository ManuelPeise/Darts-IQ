using Shared.Interfaces.Data.Repositories;
using System.Linq.Expressions;
using Shared.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Data.Database.Repositories
{
    /// <summary>Generisches Repository. Speichert nie selbst – das übernimmt die Unit of Work.</summary>
    public class Repository<TEntity> : IRepository<TEntity> where TEntity : AEntityBase
    {
        protected readonly DartIqContext Context;
        protected readonly DbSet<TEntity> DbSet;

        public Repository(DartIqContext context)
        {
            Context = context;
            DbSet = context.Set<TEntity>();
        }

        public virtual Task<TEntity?> GetByIdAsync(long id, CancellationToken ct = default)
            => DbSet.FirstOrDefaultAsync(e => e.Id == id, ct);

        public virtual async Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken ct = default)
            => await DbSet.ToListAsync(ct);

        public virtual async Task<IReadOnlyList<TEntity>> FindAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default)
            => await DbSet.Where(predicate).ToListAsync(ct);

        public virtual Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default)
            => DbSet.AnyAsync(predicate, ct);

        public virtual async Task AddAsync(TEntity entity, CancellationToken ct = default)
            => await DbSet.AddAsync(entity, ct);

        public virtual void Update(TEntity entity) => DbSet.Update(entity);

        public virtual void Remove(TEntity entity) => DbSet.Remove(entity);
    }
}
