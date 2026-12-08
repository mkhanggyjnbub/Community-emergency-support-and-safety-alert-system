using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Npgsql;

namespace SOS.Tests.Integration;

/// <summary>
/// Starts the isolated local integration fixtures when MSTest is run directly.
/// Unit-only runs never call this class. Set SOS_INTEGRATION_USE_EXTERNAL=1 to
/// use explicitly configured services instead of the workspace fixtures.
/// </summary>
internal static class IntegrationTestEnvironment
{
    private static readonly object Sync = new();
    private static Process? _postgres;
    private static Process? _redis;

    static IntegrationTestEnvironment() => AppDomain.CurrentDomain.ProcessExit += (_, _) => StopOwnedServers();

    internal static void EnsurePostgres()
    {
        if (UseExternal()) return;
        lock (Sync)
        {
            var root = FindRoot();
            var pgRoot = Path.Combine(root, ".codex-tmp", "pg18-portable");
            var pgData = Path.Combine(root, ".codex-tmp", "pg-backend-retest");
            var executable = Path.Combine(pgRoot, "bin", "postgres.exe");
            Require(executable);
            Require(Path.Combine(pgData, "PG_VERSION"));

            if (_postgres is null && !PostgresReady())
            {
                var start = new ProcessStartInfo(executable)
                {
                    WorkingDirectory = root,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                foreach (var argument in new[] { "-D", pgData, "-h", "127.0.0.1", "-p", "55432" })
                    start.ArgumentList.Add(argument);
                start.Environment["PATH"] = pgRoot + "\\bin;" + pgRoot + "\\lib;" +
                    (Environment.GetEnvironmentVariable("PATH") ?? "");
                _postgres = Process.Start(start) ?? throw new InvalidOperationException("Could not start PostgreSQL test fixture.");
                WaitUntilReady(() => PostgresReady(), _postgres, "PostgreSQL");
            }
            else if (_postgres is { HasExited: true })
            {
                throw new InvalidOperationException("PostgreSQL test fixture exited unexpectedly.");
            }

            var connection = "Host=127.0.0.1;Port=55432;Username=codex_test";
            Environment.SetEnvironmentVariable("SOS_AUTH_TEST_DATABASE", connection + ";Database=sos_auth_test");
            Environment.SetEnvironmentVariable("SOS_COMMENT_TEST_DATABASE", connection + ";Database=sos_comment_test");
            Environment.SetEnvironmentVariable("SOS_NOTIFICATION_TEST_DATABASE", connection + ";Database=sos_notification_test");
            Environment.SetEnvironmentVariable("SOS_EKYC_TEST_DATABASE", connection + ";Database=sos_ekyc_test");
            Environment.SetEnvironmentVariable("SOS_SUPPORT_POINTS_TEST_DATABASE", connection + ";Database=sos_support_points_test");
        }
    }

    internal static void EnsureRedis()
    {
        if (UseExternal()) return;
        lock (Sync)
        {
            var root = FindRoot();
            var executable = Path.Combine(root, ".codex-tmp", "redis8-win",
                "Redis-8.10.3-Windows-x64-msys2", "redis-server.exe");
            Require(executable);
            Require(Path.Combine(root, ".codex-tmp", "redis-test.conf"));
            if (_redis is null && !RedisReady())
            {
                var start = new ProcessStartInfo(executable)
                {
                    WorkingDirectory = root,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                // The MSYS2 build needs a path relative to its working directory.
                start.ArgumentList.Add(".codex-tmp/redis-test.conf");
                _redis = Process.Start(start) ?? throw new InvalidOperationException("Could not start Redis test fixture.");
                WaitUntilReady(RedisReady, _redis, "Redis");
            }
            else if (_redis is { HasExited: true })
            {
                throw new InvalidOperationException("Redis test fixture exited unexpectedly.");
            }
            Environment.SetEnvironmentVariable("SOS_COMMENT_TEST_REDIS", "127.0.0.1:56379");
        }
    }

    private static bool UseExternal() => Environment.GetEnvironmentVariable("SOS_INTEGRATION_USE_EXTERNAL") == "1" || !OperatingSystem.IsWindows();

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Database", "production_migration.sql")))
                return directory.FullName;
        throw new InvalidOperationException("Repository root could not be found for integration fixtures.");
    }

    private static void Require(string path)
    {
        if (!File.Exists(path))
            throw new InvalidOperationException($"Integration fixture is missing: {path}. Restore the portable fixtures in .codex-tmp.");
    }

    private static void WaitUntilReady(Func<bool> probe, Process process, string name)
    {
        for (var attempt = 0; attempt < 120; attempt++)
        {
            if (process.HasExited) throw new InvalidOperationException($"{name} test fixture exited with code {process.ExitCode}.");
            if (probe()) return;
            Thread.Sleep(250);
        }
        throw new InvalidOperationException($"{name} test fixture did not become ready within 30 seconds.");
    }

    private static bool PostgresReady()
    {
        try
        {
            using var connection = new NpgsqlConnection("Host=127.0.0.1;Port=55432;Database=sos_auth_test;Username=codex_test;Pooling=false;Timeout=1");
            connection.Open();
            return true;
        }
        catch (NpgsqlException) { return false; }
    }

    private static bool RedisReady()
    {
        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            client.ConnectAsync(IPAddress.Loopback, 56379, timeout.Token).GetAwaiter().GetResult();
            return true;
        }
        catch (SocketException) { return false; }
        catch (OperationCanceledException) { return false; }
    }

    private static void StopOwnedServers()
    {
        lock (Sync)
        {
            var root = FindRoot();
            if (_redis is { HasExited: false })
            {
                RunQuietly(Path.Combine(root, ".codex-tmp", "redis8-win", "Redis-8.10.3-Windows-x64-msys2", "redis-cli.exe"),
                    "-h", "127.0.0.1", "-p", "56379", "SHUTDOWN", "NOSAVE");
                if (!_redis.WaitForExit(5000)) _redis.Kill(entireProcessTree: true);
            }
            if (_postgres is { HasExited: false })
            {
                RunQuietly(Path.Combine(root, ".codex-tmp", "pg18-portable", "bin", "pg_ctl.exe"),
                    "stop", "-D", Path.Combine(root, ".codex-tmp", "pg-backend-retest"), "-m", "fast", "-w");
                if (!_postgres.WaitForExit(5000)) _postgres.Kill(entireProcessTree: true);
            }
        }
    }

    private static void RunQuietly(string file, params string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start);
            process?.WaitForExit(5000);
        }
        catch (Exception) { /* Process exit must not fail the test host. */ }
    }
}
