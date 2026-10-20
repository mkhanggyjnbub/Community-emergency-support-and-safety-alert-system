using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public class GenericRepository<TEntity> : IGenericRepository<TEntity>
    where TEntity : class
{
    public GenericRepository(SosDbContext dbContext)
    {
        DbContext = dbContext;
        Entities = dbContext.Set<TEntity>();
    }

    protected SosDbContext DbContext { get; }

    protected DbSet<TEntity> Entities { get; }

    public async Task<(IReadOnlyList<TEntity> Items, int TotalCount)> GetPageAsync(
        Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, object>> orderBy,
        int page, int pageSize, CancellationToken cancellationToken = default,
        params Expression<Func<TEntity, object>>[] includes)
    {
        if (page < 1 || pageSize is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(page));
        var query = Entities.AsNoTracking().Where(predicate);
        var total = await query.CountAsync(cancellationToken);
        foreach (var include in includes) query = query.Include(include);
        var items = await query.OrderBy(orderBy).Skip(checked((page - 1) * pageSize))
            .Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<TEntity?> GetByIdAsync(
        object[] keyValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keyValues);

        return await Entities.FindAsync(keyValues, cancellationToken);
    }

    public async Task<IReadOnlyList<TEntity>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await Entities
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<TEntity?> FirstOrDefaultAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await Entities.FirstOrDefaultAsync(predicate, cancellationToken);
    }

    public Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return Entities.AnyAsync(predicate, cancellationToken);
    }

    public Task<int> CountAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        return predicate is null
            ? Entities.CountAsync(cancellationToken)
            : Entities.CountAsync(predicate, cancellationToken);
    }

    public async Task AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        await Entities.AddAsync(entity, cancellationToken);
    }

    public async Task AddRangeAsync(
        IEnumerable<TEntity> entities,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);

        await Entities.AddRangeAsync(entities, cancellationToken);
    }

    public void Update(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        Entities.Update(entity);
    }

    public void Delete(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        Entities.Remove(entity);
    }

    public void DeleteRange(IEnumerable<TEntity> entities)
    {
        ArgumentNullException.ThrowIfNull(entities);

        Entities.RemoveRange(entities);
    }

    public async Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        try { return await DbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) when (exception.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { throw new SOS.DAL.Exceptions.PersistenceConflictException(exception); }
    }
}
