using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using SOS.DAL.Database;
using SOS.DAL.Entities;

var configPath = Path.GetFullPath(Path.Combine(
    AppContext.BaseDirectory,
    "..", "..", "..", "..", "..", "Backend", "SOS.API", "appsettings.json"));
using var config = JsonDocument.Parse(await File.ReadAllTextAsync(configPath));
var connectionString = config.RootElement
    .GetProperty("ConnectionStrings")
    .GetProperty("DefaultConnection")
    .GetString();

await using var connection = new NpgsqlConnection(connectionString);
await connection.OpenAsync();

await using (var command = new NpgsqlCommand("""
    SELECT column_name, data_type, is_nullable, coalesce(column_default, '')
    FROM information_schema.columns
    WHERE table_schema = 'public' AND table_name = 'credibility_history'
    ORDER BY ordinal_position
    """, connection))
await using (var reader = await command.ExecuteReaderAsync())
{
    while (await reader.ReadAsync())
        Console.WriteLine($"COLUMN|{reader.GetString(0)}|{reader.GetString(1)}|{reader.GetString(2)}|{reader.GetString(3)}");
}

var options = new DbContextOptionsBuilder<SosDbContext>()
    .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
    .EnableDetailedErrors()
    .EnableSensitiveDataLogging()
    .LogTo(Console.WriteLine, LogLevel.Information)
    .Options;
await using (var dbContext = new SosDbContext(options))
await using (var transaction = await dbContext.Database.BeginTransactionAsync())
{
    try
    {
        var user = await dbContext.AppUsers
            .FirstAsync(item => item.ConnectionCode == "DEMO-SUPPORTER-001");
        var previousScore = user.CredibilityScore;
        user.CredibilityScore = Math.Clamp(previousScore - 2, 0, 100);
        user.UpdatedAt = DateTime.UtcNow;
        user.CredibilityHistories.Add(new CredibilityHistory
        {
            HistoryId = Guid.NewGuid(),
            UserId = user.AppUserId,
            PointDelta = user.CredibilityScore - previousScore,
            BalanceAfter = user.CredibilityScore,
            Reason = "diagnostic rollback",
            IdempotencyKey = $"diagnostic:{Guid.NewGuid()}",
            CreatedAt = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync();
        Console.WriteLine("EF_DIAGNOSTIC|SAVE_SUCCEEDED_AND_WILL_ROLL_BACK");
    }
    catch (Exception exception)
    {
        Console.WriteLine($"EF_DIAGNOSTIC_ERROR|{exception}");
    }
    finally
    {
        await transaction.RollbackAsync();
    }
}

await using (var command = new NpgsqlCommand("""
    SELECT column_name, data_type
    FROM information_schema.columns
    WHERE table_schema = 'public'
      AND table_name = 'app_user'
      AND column_name IN ('app_user_id', 'credibility_score', 'updated_at')
    ORDER BY ordinal_position
    """, connection))
await using (var reader = await command.ExecuteReaderAsync())
{
    while (await reader.ReadAsync())
        Console.WriteLine($"APP_USER_COLUMN|{reader.GetString(0)}|{reader.GetString(1)}");
}

await using (var command = new NpgsqlCommand("""
    SELECT app_user_id, credibility_score, status
    FROM app_user
    WHERE connection_code = 'DEMO-SUPPORTER-001'
    """, connection))
await using (var reader = await command.ExecuteReaderAsync())
{
    while (await reader.ReadAsync())
        Console.WriteLine($"TARGET|{reader.GetGuid(0)}|{reader.GetInt32(1)}|{reader.GetString(2)}");
}

await using (var command = new NpgsqlCommand("""
    SELECT trigger_name, action_timing, event_manipulation, action_statement
    FROM information_schema.triggers
    WHERE event_object_schema = 'public'
      AND event_object_table IN ('app_user', 'credibility_history')
    ORDER BY event_object_table, trigger_name
    """, connection))
await using (var reader = await command.ExecuteReaderAsync())
{
    while (await reader.ReadAsync())
        Console.WriteLine($"TRIGGER|{reader.GetString(0)}|{reader.GetString(1)}|{reader.GetString(2)}|{reader.GetString(3)}");
}

await using (var command = new NpgsqlCommand("""
    SELECT pg_get_functiondef(p.oid)
    FROM pg_proc p
    JOIN pg_namespace n ON n.oid = p.pronamespace
    WHERE n.nspname = 'public' AND p.proname = 'set_updated_at'
    """, connection))
{
    var definition = await command.ExecuteScalarAsync();
    Console.WriteLine($"FUNCTION|{definition}");
}

await using (var command = new NpgsqlCommand("""
    SELECT conname, pg_get_constraintdef(oid)
    FROM pg_constraint
    WHERE conrelid = 'public.credibility_history'::regclass
    ORDER BY conname
    """, connection))
await using (var reader = await command.ExecuteReaderAsync())
{
    while (await reader.ReadAsync())
        Console.WriteLine($"CONSTRAINT|{reader.GetString(0)}|{reader.GetString(1)}");
}
