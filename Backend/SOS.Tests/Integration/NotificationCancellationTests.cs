using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Integration;

[TestClass]
public sealed class NotificationCancellationTests
{
    // Chức năng: ẩn thông báo đã tạo. Arrange: thông báo đã lên lịch, thông báo ẩn sẵn và lượt gửi lại đến hạn.
    // Act: người tạo ẩn thông báo rồi worker nhận hàng đợi. Assert: danh sách người tạo không còn mục ẩn, nhưng worker vẫn nhận đủ các mục đến hạn.
    [TestMethod]
    [TestCategory("UT112-06")]
    [TestCategory("BR204-01")]
    public async Task UT112_06_DeleteScheduledNotification_HidesCreatorListing_PreservesWorkerDelivery()
    {
        IntegrationTestEnvironment.EnsurePostgres();
        var connectionString = Environment.GetEnvironmentVariable("SOS_NOTIFICATION_TEST_DATABASE");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Set SOS_NOTIFICATION_TEST_DATABASE to the isolated localhost database sos_notification_test.");

        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.IsTrue(settings.Host is "localhost" or "127.0.0.1");
        Assert.AreEqual("sos_notification_test", settings.Database);
        var schema = "notification_test_" + Guid.NewGuid().ToString("N");
        settings.SearchPath = schema + ",public";
        await using var connection = new NpgsqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE SCHEMA {schema}", connection))
            await create.ExecuteNonQueryAsync();

        try
        {
            var dbOptions = new DbContextOptionsBuilder<SosDbContext>()
                .UseNpgsql(connection, options => options.UseNetTopologySuite()).Options;
            await using var db = new SosDbContext(dbOptions);
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Database", "production_migration.sql")))
                directory = directory.Parent;
            Assert.IsNotNull(directory);
            var databasePath = Path.Combine(directory.FullName, "Database");
            var baseSchema = await File.ReadAllTextAsync(Path.Combine(databasePath, "production_migration.sql"));
            var tables = string.Join('\n', new[] { "staff", "notification", "notification_recipient" }
                .Select(name => Regex.Match(baseSchema, $@"CREATE TABLE {name} \(.*?\n\);", RegexOptions.Singleline).Value))
                .Replace("uuidv7()", "gen_random_uuid()", StringComparison.Ordinal);
            // Sơ đồ production đã chứa đầy đủ cột của thông báo quản lý; ca này chỉ cần ba bảng liên quan.
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE app_user (app_user_id uuid PRIMARY KEY, user_type varchar(30), status varchar(30));
                CREATE TABLE login_device (app_user_id uuid, revoked_at timestamptz);
                """);
            await using (var createTables = new NpgsqlCommand(tables, connection))
                await createTables.ExecuteNonQueryAsync();
            var ownerId = Guid.NewGuid();
            var scheduledId = Guid.NewGuid();
            var legacyHiddenId = Guid.NewGuid();
            var legacyProcessingId = Guid.NewGuid();
            var unaffectedId = Guid.NewGuid();
            var now = DateTime.UtcNow;
            var due = now.AddHours(-1);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO staff (staff_id, staff_code, position, email, full_name, status, google_sub)
                VALUES ({ownerId}, 'FIXTURE', 'Dispatcher', 'staff@example.test', 'Fixture staff', 'active', 'fixture-staff');

                INSERT INTO notification (notification_id, created_by_staff_id, notification_type, title,
                    content, lifecycle_status, scheduled_at, processing_started_at, is_hidden_by_creator)
                VALUES
                    ({scheduledId}, {ownerId}, 'normal', 'Scheduled', 'Test', 'scheduled', {due}, NULL, false),
                    ({legacyHiddenId}, {ownerId}, 'normal', 'Hidden', 'Test', 'scheduled', {due}, NULL, true),
                    ({legacyProcessingId}, {ownerId}, 'normal', 'Hidden retry', 'Test', 'processing', {due}, {due}, true),
                    ({unaffectedId}, {ownerId}, 'normal', 'Due', 'Test', 'scheduled', {due}, NULL, false);
                """);

            var repository = new NotificationRepository(db);
            var service = new NotificationService(repository, Mock.Of<ISafetyCircleRepository>(),
                Mock.Of<IUserRepository>(), new StaffRepository(db), Mock.Of<INotificationRealtimePublisher>(),
                NullLogger<NotificationService>.Instance);
            var controller = new NotificationController(service)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(
                        [
                            new Claim(ClaimTypes.NameIdentifier, ownerId.ToString()),
                            new Claim(AuthConstants.LoginTypeClaim, AuthConstants.StaffLoginType),
                            new Claim(ClaimTypes.Role, "Dispatcher")
                        ], "fixture"))
                    }
                }
            };
            await using var editorDb = new SosDbContext(dbOptions);
            var staleEdit = await editorDb.Notifications.SingleAsync(row => row.NotificationId == scheduledId);

            Assert.AreEqual(0, await repository.DeleteCreatedNotificationAsync(scheduledId, Guid.NewGuid()));
            Assert.IsInstanceOfType<NoContentResult>(await controller.DeleteCreatedNotification(scheduledId, default));
            var list = await controller.SearchCreatedNotifications(new CreatedNotificationQuery
            {
                SendingType = "scheduled",
                Status = NotificationConstants.ScheduledStatus
            }, default);
            var page = (NotificationPageResponse<CreatedNotificationResponse>)((OkObjectResult)list.Result!).Value!;
            Assert.AreEqual(unaffectedId, page.Items.Single().NotificationId);

            staleEdit.Title = "Stale edit";
            await Assert.ThrowsExactlyAsync<DbUpdateConcurrencyException>(() => editorDb.SaveChangesAsync());

            foreach (var id in new[] { scheduledId, legacyHiddenId })
            {
                var notification = await db.Notifications.AsNoTracking().SingleAsync(row => row.NotificationId == id);
                Assert.IsTrue(notification.IsHiddenByCreator);
                Assert.AreEqual(0, notification.DeliveryAttempts);
            }

            var claimed = await repository.ClaimDueScheduledAsync(now, 20);
            CollectionAssert.AreEquivalent(
                new[] { scheduledId, legacyHiddenId, legacyProcessingId, unaffectedId },
                claimed.Select(notification => notification.NotificationId).ToArray());
            Assert.IsTrue(claimed.All(notification => notification.LifecycleStatus == "processing"));
            Assert.AreEqual(0, await repository.DeleteCreatedNotificationAsync(unaffectedId, ownerId));
        }
        finally
        {
            await using var drop = new NpgsqlCommand($"DROP SCHEMA {schema} CASCADE", connection);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
