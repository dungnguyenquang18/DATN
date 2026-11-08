using ART.BE.Shared.Base;

namespace ART.BE.BL.Base
{
    /// <summary>
    /// Quản lý các repository và giao dịch cơ sở dữ liệu.
    /// </summary>
    public interface IUnitOfWork : IDisposable
    {
        IBaseRepository<TEntity> Repository<TEntity>() where TEntity : BaseEntity;
        Task<int> SaveChangesAsync();
        Task BeginTransactionAsync();
        Task CommitTransactionAsync();
        Task RollbackTransactionAsync();
    }
}
