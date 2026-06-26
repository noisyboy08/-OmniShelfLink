namespace OmniShelfLink.Domain.Interfaces;

public interface IRepository<T> where T : class
{
    Task<T?>            GetByIdAsync(int id, CancellationToken ct = default);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken ct = default);
    Task                AddAsync(T entity, CancellationToken ct = default);
    void                Update(T entity);
    void                Delete(T entity);
}
