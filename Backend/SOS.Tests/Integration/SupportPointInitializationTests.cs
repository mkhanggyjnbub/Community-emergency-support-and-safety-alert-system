using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Implementations;
using SOS.Shared.Constants;

namespace SOS.Tests.Integration;

[TestClass]
public sealed class SupportPointInitializationTests
{
    [TestMethod]
    public async Task BackendInitializationIsIdempotent()
    {
        IntegrationTestEnvironment.EnsurePostgres();
        var connectionString = Environment.GetEnvironmentVariable("SOS_SUPPORT_POINTS_TEST_DATABASE");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Set SOS_SUPPORT_POINTS_TEST_DATABASE after running the PostgreSQL migration fixture.");

        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        if (connection.Host is not ("localhost" or "127.0.0.1" or "::1") ||
            connection.Database != "sos_support_points_test")
        {
            Assert.Fail("Use the disposable localhost database sos_support_points_test.");
        }

        await using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql(connection.ConnectionString, options => options.UseNetTopologySuite()).Options);
        var userId = Guid.NewGuid();
        var changedAt = DateTime.UtcNow;
        var repository = new SupporterPerformanceRepository(db);

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var connectionCode = $"fixture-{userId:N}";
            var email = $"fixture-{userId:N}@example.test";
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO public.app_user (app_user_id, user_type, connection_code, email, full_name, google_sub)
                VALUES ({userId}, 'Customer', {connectionCode}, {email}, 'Fixture customer', {connectionCode})
                """);

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public.app_user SET user_type = 'Supporter', supporter_status = 'active'
                WHERE app_user_id = {userId}
                """);
            await repository.InitializePointsIfMissingAsync(userId, SupporterPointDefaults.InitialBalance, changedAt, default);
            await repository.InitializePointsIfMissingAsync(userId, SupporterPointDefaults.InitialBalance, changedAt, default);

            var history = await db.SupportPointHistories.AsNoTracking().SingleAsync(row => row.SupporterUserId == userId);
            Assert.AreEqual(SupportPointEventTypes.AccountInitialization, history.EventType);
            Assert.AreEqual(80, history.PointDelta);
            Assert.AreEqual(80, history.BalanceAfter);
            Assert.AreEqual($"supporter-initial:{userId:N}", history.IdempotencyKey);
            var balance = await db.Database.SqlQuery<int>($"""
                SELECT current_support_points AS "Value" FROM public.supporter_performance WHERE supporter_user_id = {userId}
                """).SingleAsync();
            Assert.AreEqual(80, balance);

            await transaction.RollbackAsync();
        }

        Assert.IsFalse(await db.SupportPointHistories.AnyAsync(row => row.SupporterUserId == userId));
    }
}
