using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Ekyc;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.Tests.Integration;

[TestClass]
public sealed class EkycDocumentFingerprintTests
{
    [TestMethod]
    public async Task ConcurrentApprovalsOfSameDocumentOnlyVerifyOneAccount()
    {
        var connectionString = Environment.GetEnvironmentVariable("SOS_EKYC_TEST_DATABASE");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Set SOS_EKYC_TEST_DATABASE to an isolated localhost database named sos_ekyc_test.");
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.IsTrue(settings.Host is "localhost" or "127.0.0.1");
        Assert.AreEqual("sos_ekyc_test", settings.Database);
        var schema = "ekyc_test_" + Guid.NewGuid().ToString("N");
        settings.SearchPath = schema + ",public";
        await using var connection = new NpgsqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        await ExecuteAsync(connection, $"CREATE SCHEMA {schema}");
        try
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "Database", "production_migration.sql")))
                root = root.Parent;
            Assert.IsNotNull(root);
            var database = Path.Combine(root.FullName, "Database");
            var baseline = await File.ReadAllTextAsync(Path.Combine(database, "production_migration.sql"));
            var tables = string.Join("\n", new[] { "ekyc_verification", "notification", "notification_recipient" }
                .Select(table => Regex.Match(baseline, $@"CREATE TABLE {table} \(.*?\n\);", RegexOptions.Singleline).Value));
            tables = Regex.Replace(tables, @"(?m)^    document_fingerprint bytea,\r?\n", "");
            await ExecuteAsync(connection, tables.Replace("uuidv7()", "gen_random_uuid()", StringComparison.Ordinal));
            await ExecuteAsync(connection, """
                INSERT INTO ekyc_verification (app_user_id, status, document_reference)
                VALUES (gen_random_uuid(), 'approved', 'existing-reference');
                """);
            var migrations = Path.Combine(database, "migrations");
            // The notification migration also alters account tables, which this fixture does not need.
            var notificationMigration = await File.ReadAllTextAsync(Path.Combine(migrations, "20261102_create_managed_notifications.sql"));
            await ExecuteAsync(connection, "BEGIN;\n" + notificationMigration[notificationMigration.IndexOf("ALTER TABLE notification", StringComparison.Ordinal)..]);
            var fingerprintMigration = await File.ReadAllTextAsync(Path.Combine(migrations, "20261130_add_ekyc_document_fingerprint.sql"));
            await ExecuteAsync(connection, fingerprintMigration);
            await ExecuteAsync(connection, fingerprintMigration);

            var options = new DbContextOptionsBuilder<SosDbContext>()
                .UseNpgsql(settings.ConnectionString, postgres => postgres.UseNetTopologySuite()).Options;
            var now = DateTime.UtcNow;
            var first = ProcessingSession(now);
            var second = ProcessingSession(now);
            var missingNumber = ProcessingSession(now);
            await using var db = new SosDbContext(options);
            db.EkycVerifications.AddRange(first, second, missingNumber);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var fingerprint = Enumerable.Repeat((byte)0x56, 32).ToArray();
            var passed = new EkycProviderResult(false,
                EkycVerdicts.StepNames.Select(step => new EkycStepResult(step, step == "ocr" ? "Extracted" : "Passed")).ToArray());
            async Task<bool> CompleteAsync(EkycVerification session, EkycProviderResult result)
            {
                await using var workerContext = new SosDbContext(options);
                return await new EkycRepository(workerContext).CompleteAsync(session.AppUserId, session.VerificationId, result, now, default);
            }

            var result = passed with { DocumentFingerprint = fingerprint };
            var completed = await Task.WhenAll(CompleteAsync(first, result), CompleteAsync(second, result));
            Assert.IsTrue(completed.All(value => value));
            Assert.IsTrue(await CompleteAsync(missingNumber, passed));

            var rows = await db.EkycVerifications.AsNoTracking().ToListAsync();
            var approved = rows.Single(row => row.DocumentFingerprint is not null);
            CollectionAssert.AreEqual(fingerprint, approved.DocumentFingerprint);
            Assert.AreEqual("approved", approved.Status);
            var duplicate = rows.Single(row => row.Status == "rejected");
            EkycStoredSummary.Load(duplicate);
            Assert.AreEqual("DOCUMENT_ALREADY_VERIFIED", duplicate.SafeErrorCode);
            Assert.IsNull(duplicate.DocumentFingerprint);
            var incomplete = rows.Single(row => row.VerificationId == missingNumber.VerificationId);
            EkycStoredSummary.Load(incomplete);
            Assert.AreEqual("pending", incomplete.Status);
            Assert.AreEqual("DOCUMENT_NUMBER_UNAVAILABLE", incomplete.SafeErrorCode);
            Assert.IsNull(rows.Single(row => row.DocumentReference == "existing-reference").DocumentFingerprint);
            Assert.AreEqual(1, await db.Notifications.CountAsync(row => row.NotificationType == NotificationConstants.IdentityApprovedType));

            var constraintError = await Assert.ThrowsExactlyAsync<PostgresException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE ekyc_verification SET document_fingerprint = {fingerprint} WHERE verification_id = {duplicate.VerificationId}"));
            Assert.AreEqual(PostgresErrorCodes.UniqueViolation, constraintError.SqlState);
            Assert.AreEqual("ux_ekyc_document_fingerprint", constraintError.ConstraintName);
        }
        finally
        {
            await ExecuteAsync(connection, $"DROP SCHEMA {schema} CASCADE");
        }
    }

    private static EkycVerification ProcessingSession(DateTime now)
    {
        var session = new EkycVerification
        {
            VerificationId = Guid.CreateVersion7(),
            AppUserId = Guid.CreateVersion7(),
            ProviderMode = "VNPT",
            Status = "processing",
            ProcessingState = "processing",
            SubmittedAt = now,
            LeaseExpiresAt = now.AddMinutes(7)
        };
        EkycStoredSummary.Save(session);
        return session;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
