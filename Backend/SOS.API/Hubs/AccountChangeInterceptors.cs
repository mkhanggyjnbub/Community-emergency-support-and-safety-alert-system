using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace SOS.API.Hubs;

public sealed class AccountSaveInterceptor(AccountChangeBuffer changes) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (data.Context is not null) changes.Capture(data.Context);
        return ValueTask.FromResult(result);
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result,
        CancellationToken cancellationToken = default)
    {
        await changes.SavedAsync(data.Context?.Database.CurrentTransaction is not null);
        return result;
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData data, CancellationToken cancellationToken = default)
    { changes.SaveFailed(); return Task.CompletedTask; }
    public override Task SaveChangesCanceledAsync(DbContextEventData data, CancellationToken cancellationToken = default)
    { changes.SaveFailed(); return Task.CompletedTask; }
}

public sealed class AccountTransactionInterceptor(AccountChangeBuffer changes) : DbTransactionInterceptor
{
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data,
        CancellationToken cancellationToken = default) => changes.CommittedAsync();
    public override Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData data,
        CancellationToken cancellationToken = default)
    { changes.RolledBack(); return Task.CompletedTask; }
    public override Task TransactionFailedAsync(DbTransaction transaction, TransactionErrorEventData data,
        CancellationToken cancellationToken = default)
    { changes.RolledBack(); return Task.CompletedTask; }
}
