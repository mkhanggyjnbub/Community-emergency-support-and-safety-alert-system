using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.DAL.Exceptions;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using NetTopologySuite.Geometries;
using SOS.BLL.Policies.Credibility;

namespace SOS.BLL.Services.Implementations;

public sealed class ProfileService(IUserRepository users, IStaffRepository staff, IAvatarStorage avatars,
    IRequestValidator<UpdateProfileRequest> validator, ILogger<ProfileService> logger, IAuthUnitOfWork unitOfWork,
    ProfileAddressCatalog addresses, IRescueArrivalService? rescueArrival = null,
    CredibilityAccessPolicy? credibilityPolicy = null,
    ICredibilityAccessService? credibilityAccess = null) : IProfileService
{
    public async Task<ProfileResponse> GetProfileAsync(Guid userId, string loginType, CancellationToken cancellationToken = default)
    {
        if (loginType == "USER")
        {
            var (userList, _) = await users.GetPageAsync(u => u.AppUserId == userId, u => u.AppUserId, 1, 1, cancellationToken, u => u.SupporterPerformance!);
            var user = userList.FirstOrDefault() ?? await users.FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);
            return (user ?? throw new KeyNotFoundException("Profile not found.")).ToProfileResponse() with {
                IsEkycVerified = await users.ExistsAsync(u => u.AppUserId == userId && u.EkycVerifications.Any(v => v.Status == "approved"), cancellationToken)
            };
        }
        if (loginType == "STAFF") return (await staff.FirstOrDefaultAsync(s => s.StaffId == userId, cancellationToken)
            ?? throw new KeyNotFoundException("Profile not found.")).ToProfileResponse();
        throw new RequestValidationException("Unsupported login type.");
    }
    public async Task<ProfileResponse> UpdateProfileAsync(Guid userId, string loginType, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        validator.ValidateAndThrow(request);
        var selection = addresses.Resolve(request.ProvinceCode, request.CommuneCode)
            ?? addresses.Resolve(request.Address);
        if (selection is not null)
            request = request with
            {
                Address = selection.CanonicalAddress,
                ProvinceCode = selection.ProvinceCode,
                CommuneCode = selection.CommuneCode
            };
        string? previousAvatar = null;
        var result = await unitOfWork.ExecuteAsync($"auth:owner:{userId:N}",
            ct => UpdateCoreAsync(userId, loginType, request, url => previousAvatar = url, ct), cancellationToken);
        // ExecuteAsync returns only after commit. A failed replacement must keep the old image.
        if (request.Avatar is not null && previousAvatar != result.AvatarUrl)
        {
            var oldPublicId = avatars.GetOwnedPublicId(previousAvatar, $"avatars/{loginType.ToLowerInvariant()}/{userId:N}/");
            if (oldPublicId is not null)
            {
                try { await avatars.DeleteAsync(oldPublicId, CancellationToken.None); }
                catch (Exception) { logger.LogWarning("Could not delete a replaced profile avatar."); }
            }
        }
        return result;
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
            if (isAvailable && credibilityAccess is not null)
                await credibilityAccess.EnsureAllowedAsync(userId, CredibilityFeatureCodes.SupporterReady, ct);
            else if (isAvailable)
                credibilityPolicy?.EnsureAllowed(CredibilityFeatureCodes.SupporterReady, user.CredibilityScore,
                    AccountSuspensionState.IsSuspended(user, DateTime.UtcNow),
                    AccountSuspensionState.IsActive(user, DateTime.UtcNow));
            if (isAvailable && (!string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase) ||
                                !string.Equals(user.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Only active Supporters can receive support requests.");

            user.IsAvailableForSupport = isAvailable;
            if (!isAvailable)
            {
                user.SupportLocation = null;
                user.SupportLocationCapturedAt = null;
            }
            user.UpdatedAt = DateTime.UtcNow;
            await users.SaveChangesAsync(ct);
            return (UserProfileResponse)user.ToProfileResponse() with {
                IsEkycVerified = await users.ExistsAsync(u => u.AppUserId == userId && u.EkycVerifications.Any(v => v.Status == "approved"), ct)
            };
        }, cancellationToken);
    }
    public async Task UpdateSupportLocationAsync(Guid userId, string loginType, UpdateSupportLocationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (loginType != "USER") throw new UnauthorizedAccessException("Only Supporters can update a support location.");
        if (!double.IsFinite(request.Latitude) || request.Latitude is < -90 or > 90 ||
            !double.IsFinite(request.Longitude) || request.Longitude is < -180 or > 180)
            throw new RequestValidationException("The support location is invalid.");

        var capturedAt = request.CapturedAt.UtcDateTime;
        var now = DateTime.UtcNow;
        if (capturedAt < now.AddMinutes(-10) || capturedAt > now.AddMinutes(2))
            throw new RequestValidationException("The support location timestamp is stale or in the future.");

        var locationUpdated = await unitOfWork.ExecuteAsync($"auth:owner:{userId:N}", async ct =>
        {
            var user = await users.FirstOrDefaultAsync(u => u.AppUserId == userId, ct)
                ?? throw new KeyNotFoundException("Profile not found.");
            if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Only Supporters can update a support location.");
            if (!user.IsAvailableForSupport)
                throw new InvalidOperationException("Enable support availability before updating location.");
            if (user.SupportLocationCapturedAt >= capturedAt)
                return false;

            user.SupportLocation = new Point(request.Longitude, request.Latitude) { SRID = 4326 };
            user.SupportLocationCapturedAt = capturedAt;
            user.UpdatedAt = now;
            await users.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);

        if (locationUpdated && rescueArrival is not null)
            await rescueArrival.EvaluateAsync(
                userId,
                request.Latitude,
                request.Longitude,
                cancellationToken);
    }
    private async Task<ProfileResponse> UpdateCoreAsync(Guid userId, string loginType, UpdateProfileRequest request, Action<string?> rememberPreviousAvatar, CancellationToken cancellationToken)
    {
        var user = loginType == "USER" ? await users.FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken) : null;
        var employee = loginType == "STAFF" ? await staff.FirstOrDefaultAsync(s => s.StaffId == userId, cancellationToken) : null;
        if (loginType is not ("USER" or "STAFF")) throw new RequestValidationException("Unsupported login type.");
        if (user is null && employee is null) throw new KeyNotFoundException("Profile not found.");
        var effectiveName = string.IsNullOrWhiteSpace(request.FullName) ? user?.FullName ?? employee?.FullName : request.FullName.Trim();
        var effectivePhone = request.ClearPhoneNumber ? null
            : string.IsNullOrWhiteSpace(request.PhoneNumber) ? user?.PhoneNumber ?? employee?.PhoneNumber : request.PhoneNumber.Trim();
        if (string.IsNullOrWhiteSpace(effectiveName) || string.IsNullOrWhiteSpace(effectivePhone)
            || !System.Text.RegularExpressions.Regex.IsMatch(effectivePhone.Trim(), @"^\+?[0-9][0-9 ]{7,18}[0-9]$"))
            throw new RequestValidationException("Full name and phone number are required to update your profile.");
        if (user is not null)
        {
            var effectiveAddress = request.ClearAddress ? null : string.IsNullOrWhiteSpace(request.Address) ? user.Address : request.Address;
            var effectiveSelection = request.ClearAddress ? null
                : addresses.Resolve(request.ProvinceCode, request.CommuneCode) ?? addresses.Resolve(user.ProvinceCode, user.CommuneCode)
                    ?? addresses.Resolve(effectiveAddress);
            var effectiveGender = string.IsNullOrWhiteSpace(request.Gender) ? user.Gender : request.Gender;
            var effectiveDob = request.ClearDateOfBirth ? null : request.DateOfBirth ?? user.DateOfBirth;
            if (effectiveSelection is null || string.IsNullOrWhiteSpace(effectiveGender)
                || !new[] { "Male", "Female", "Other" }.Contains(effectiveGender.Trim(), StringComparer.OrdinalIgnoreCase)
                || effectiveDob is null || effectiveDob > DateOnly.FromDateTime(DateTime.UtcNow))
                throw new RequestValidationException("Gender, date of birth, province/city and ward/commune are required to update your profile.");
        }
        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim().Replace(" ", "");
        if (phone is not null && (user is not null
            ? await users.ExistsAsync(u => u.AppUserId != userId && u.PhoneNumber == phone, cancellationToken)
            : await staff.ExistsAsync(s => s.StaffId != userId && s.PhoneNumber == phone, cancellationToken)))
            throw new ConflictException("Phone number is already registered.");
        rememberPreviousAvatar(user?.AvatarUrl ?? employee?.AvatarUrl);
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
                if (request.ClearAddress)
                {
                    user.Address = null;
                    user.ProvinceCode = null;
                    user.CommuneCode = null;
                }
                else if (!string.IsNullOrWhiteSpace(request.Address))
                {
                    var selection = addresses.Resolve(request.ProvinceCode, request.CommuneCode)
                        ?? addresses.Resolve(request.Address)
                        ?? throw new RequestValidationException("Select a valid province/city and ward/commune.");
                    user.Address = selection.CanonicalAddress;
                    user.ProvinceCode = string.IsNullOrWhiteSpace(selection.ProvinceCode) ? null : selection.ProvinceCode;
                    user.CommuneCode = string.IsNullOrWhiteSpace(selection.CommuneCode) ? null : selection.CommuneCode;
                }
                if (avatarUrl is not null) user.AvatarUrl = avatarUrl;
                user.UpdatedAt = DateTime.UtcNow; await users.SaveChangesAsync(cancellationToken);
                return user.ToProfileResponse() with {
                    IsEkycVerified = await users.ExistsAsync(u => u.AppUserId == userId && u.EkycVerifications.Any(v => v.Status == "approved"), cancellationToken)
                };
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
