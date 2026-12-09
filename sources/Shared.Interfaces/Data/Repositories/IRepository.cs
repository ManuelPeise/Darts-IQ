using System.Linq.Expressions;
using Shared.Models.Entities;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IRepository<TEntity> where TEntity : AEntityBase
    {
        Task<TEntity?> GetByIdAsync(long id, CancellationToken ct = default);
        Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken ct = default);
        Task<IReadOnlyList<TEntity>> FindAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default);
        Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default);
        Task AddAsync(TEntity entity, CancellationToken ct = default);
        void Update(TEntity entity);
        void Remove(TEntity entity);
    }
}
