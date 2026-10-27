using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class AuthUnitOfWork(SosDbContext context) : IAuthUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(string lockKey, Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        // Discard discovery snapshots before the authoritative locked read.
        context.ChangeTracker.Clear();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Serialize OTP use and session changes across API instances. A hash collision only adds contention.
        // Staff status changes serialize the last-administrator check as well as the target account.
        // Email writers share one cross-domain lock so User/Staff uniqueness checks cannot race.
        // Remove only the trusted prefix; email text itself may legally contain a pipe character.
        var keys = lockKey.StartsWith("auth:email-write|", StringComparison.Ordinal)
            ? new[] { "auth:account-email", lockKey["auth:email-write|".Length..] }
            : lockKey.StartsWith("auth:registration:", StringComparison.Ordinal)
                ? new[] { "auth:account-email", lockKey }
                : lockKey.StartsWith("auth:staff-status|", StringComparison.Ordinal) ? lockKey.Split('|') : [lockKey];
        foreach (var key in keys.Distinct().OrderBy(k => k, StringComparer.Ordinal))
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        try
        {
            var result = await operation(cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateException exception) when (exception.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            throw new PersistenceConflictException(exception);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new AuthTokenConcurrencyException(exception);
        }
    }
}
