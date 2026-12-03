using System.Text.Json;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Caching;
using StackExchange.Redis;

namespace SOS.BLL.Services.Implementations;

public interface IDeviceLoginChallengeStore
{
    Task<DeviceLoginChallenge?> ReadAsync(Guid accountId, CancellationToken ct);
    Task WriteAsync(Guid accountId, DeviceLoginChallenge challenge, CancellationToken ct);
    Task<bool> ReserveOtpEmailAsync(Guid accountId, TimeSpan cooldown, CancellationToken ct);
}

public sealed class RedisDeviceLoginChallengeStore(
    IConnectionMultiplexer connection, IOptions<RedisOptions> options, TimeProvider time) : IDeviceLoginChallengeStore
{
    public async Task<DeviceLoginChallenge?> ReadAsync(Guid accountId, CancellationToken ct)
    {
        var value = await connection.GetDatabase().StringGetAsync(Key(accountId)).WaitAsync(ct);
        return value.IsNull ? null : JsonSerializer.Deserialize<DeviceLoginChallenge>((string)value!);
    }

    public async Task WriteAsync(Guid accountId, DeviceLoginChallenge challenge, CancellationToken ct)
    {
        var remaining = challenge.ExpiresAt - time.GetUtcNow().UtcDateTime;
        if (remaining <= TimeSpan.Zero) return;
        await connection.GetDatabase().StringSetAsync(
            Key(accountId), JsonSerializer.Serialize(challenge), remaining).WaitAsync(ct);
    }

    public Task<bool> ReserveOtpEmailAsync(Guid accountId, TimeSpan cooldown, CancellationToken ct) =>
        connection.GetDatabase().StringSetAsync(
            Key(accountId) + ":otp-email", "1", cooldown, When.NotExists).WaitAsync(ct);

    private string Key(Guid accountId) => $"{options.Value.InstanceName}:device-login:{accountId:N}";
}

public sealed record DeviceLoginChallenge(
    Guid Id, Guid PreviousSessionId, string DeviceIdentifier, string DeviceName, string Platform,
    string VerificationHash, string CredentialVersion, DateTime CreatedAt, DateTime ExpiresAt,
    bool? Approved = null, string? OtpHash = null, DateTime? OtpExpiresAt = null, int OtpAttempts = 0);
