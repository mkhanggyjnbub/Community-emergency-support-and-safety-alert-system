using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.DAL.Exceptions;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class ProfileService(IUserRepository users, IStaffRepository staff, IAvatarStorage avatars,
    IRequestValidator<UpdateProfileRequest> validator, ILogger<ProfileService> logger, IAuthUnitOfWork unitOfWork) : IProfileService
{
    public async Task<ProfileResponse> GetProfileAsync(Guid userId, string loginType, CancellationToken cancellationToken = default)
    {
        if (loginType == "USER")
        {
            var (userList, _) = await users.GetPageAsync(u => u.AppUserId == userId, u => u.AppUserId, 1, 1, cancellationToken, u => u.SupporterPerformance!);
            var user = userList.FirstOrDefault() ?? await users.FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);
            return (user ?? throw new KeyNotFoundException("Profile not found.")).ToProfileResponse();
        }
        if (loginType == "STAFF") return (await staff.FirstOrDefaultAsync(s => s.StaffId == userId, cancellationToken)
            ?? throw new KeyNotFoundException("Profile not found.")).ToProfileResponse();
        throw new RequestValidationException("Unsupported login type.");
    }
    public async Task<ProfileResponse> UpdateProfileAsync(Guid userId, string loginType, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        validator.ValidateAndThrow(request);
        return await unitOfWork.ExecuteAsync($"auth:owner:{userId:N}", ct => UpdateCoreAsync(userId, loginType, request, ct), cancellationToken);
    }
    public async Task<UserProfileResponse> UpdateSupportAvailabilityAsync(Guid userId, string loginType, bool isAvailable, CancellationToken cancellationToken = default)
    {
        if (loginType != "USER") throw new UnauthorizedAccessException("Only Supporters can change support availability.");
        return await unitOfWork.ExecuteAsync($"auth:owner:{userId:N}", async ct =>
        {
            var user = await users.FirstOrDefaultAsync(u => u.AppUserId == userId, ct)
                ?? throw new KeyNotFoundException("Profile not found.");
            if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Only Supporters can change support availability.");
            if (isAvailable && (!string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase) ||
                                !string.Equals(user.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Only active Supporters can receive support requests.");

            user.IsAvailableForSupport = isAvailable;
            user.UpdatedAt = DateTime.UtcNow;
            await users.SaveChangesAsync(ct);
            return (UserProfileResponse)user.ToProfileResponse();
        }, cancellationToken);
    }
    private async Task<ProfileResponse> UpdateCoreAsync(Guid userId, string loginType, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = loginType == "USER" ? await users.FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken) : null;
        var employee = loginType == "STAFF" ? await staff.FirstOrDefaultAsync(s => s.StaffId == userId, cancellationToken) : null;
        if (loginType is not ("USER" or "STAFF")) throw new RequestValidationException("Unsupported login type.");
        if (user is null && employee is null) throw new KeyNotFoundException("Profile not found.");
        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim().Replace(" ", "");
        if (phone is not null && (user is not null
            ? await users.ExistsAsync(u => u.AppUserId != userId && u.PhoneNumber == phone, cancellationToken)
            : await staff.ExistsAsync(s => s.StaffId != userId && s.PhoneNumber == phone, cancellationToken)))
            throw new ConflictException("Phone number is already registered.");
        string? publicId = null, avatarUrl = null;
        if (request.Avatar is not null)
        {
            await using var buffer = new MemoryStream();
            var chunk = new byte[16384];
            int count;
            while ((count = await request.Avatar.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + count > UpdateProfileRequestValidator.MaxAvatarBytes) throw new RequestValidationException("Avatar must be no larger than 5 MB.");
                await buffer.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
            }
            var mime = UpdateProfileRequestValidator.ValidateImage(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), request.AvatarFileName!, request.AvatarContentType);
            buffer.Position = 0;
            // Never overwrite the currently referenced avatar before the database save succeeds.
            publicId = $"avatars/{loginType.ToLowerInvariant()}/{userId:N}/{Guid.NewGuid():N}";
            try { avatarUrl = await avatars.UploadAsync(publicId, buffer, request.AvatarFileName!, mime, buffer.Length, cancellationToken); }
            catch (OperationCanceledException) { await CleanupAsync(publicId); throw; }
            catch (AvatarStorageException) { await CleanupAsync(publicId); throw new ProfileStorageUnavailableException(); }
        }
        try
        {
            if (user is not null)
            {
                if (!string.IsNullOrWhiteSpace(request.FullName)) user.FullName = request.FullName.Trim();
                if (request.ClearPhoneNumber || phone is not null) user.PhoneNumber = phone;
                if (!string.IsNullOrWhiteSpace(request.Gender)) user.Gender = char.ToUpperInvariant(request.Gender.Trim()[0]) + request.Gender.Trim()[1..].ToLowerInvariant();
                if (request.ClearDateOfBirth || request.DateOfBirth is not null) user.DateOfBirth = request.DateOfBirth;
                if (request.ClearAddress || !string.IsNullOrWhiteSpace(request.Address)) user.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
                if (avatarUrl is not null) user.AvatarUrl = avatarUrl;
                user.UpdatedAt = DateTime.UtcNow; await users.SaveChangesAsync(cancellationToken);
                return user.ToProfileResponse();
            }
            if (!string.IsNullOrWhiteSpace(request.FullName)) employee!.FullName = request.FullName.Trim();
            if (request.ClearPhoneNumber || phone is not null) employee!.PhoneNumber = phone;
            if (avatarUrl is not null) employee!.AvatarUrl = avatarUrl;
            employee!.UpdatedAt = DateTime.UtcNow; await staff.SaveChangesAsync(cancellationToken);
            return employee!.ToProfileResponse();
        }
        catch (Exception exception)
        {
            if (publicId is not null) await CleanupAsync(publicId);
            if (exception is PersistenceConflictException) throw new ConflictException("Phone number is already registered.");
            throw;
        }
    }
    private async Task CleanupAsync(string publicId)
    {
        try { await avatars.DeleteAsync(publicId, CancellationToken.None); }
        catch (Exception) { logger.LogWarning("Could not clean up a pending avatar upload."); }
    }
}
