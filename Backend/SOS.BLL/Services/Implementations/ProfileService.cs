using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Profile;

namespace SOS.BLL.Services.Implementations;

public sealed class ProfileService : IProfileService
{
    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly SOS.DAL.ExternalServices.Interfaces.IAvatarStorage _avatarStorage;

    public ProfileService(IUserRepository userRepository, IStaffRepository staffRepository, SOS.DAL.ExternalServices.Interfaces.IAvatarStorage avatarStorage)
    {
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _avatarStorage = avatarStorage;
    }

    public async Task<ProfileResponse> GetProfileAsync(Guid userId, string loginType, CancellationToken cancellationToken = default)
    {
        if (string.Equals(loginType, AuthConstants.UserLoginType, StringComparison.OrdinalIgnoreCase))
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);
            if (user == null)
            {
                throw new KeyNotFoundException("User not found.");
            }

            if (string.IsNullOrWhiteSpace(user.ConnectionCode))
            {
                user.ConnectionCode = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
                _userRepository.Update(user);
                await _userRepository.SaveChangesAsync(cancellationToken);
            }

            return new UserProfileResponse
            {
                Id = user.AppUserId,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                AvatarUrl = user.AvatarUrl,
                CreatedAt = user.CreatedAt,
                Status = user.Status,
                EmailVerifiedAt = user.EmailVerifiedAt,
                ConnectionCode = user.ConnectionCode,
                CredibilityScore = user.CredibilityScore,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                Address = user.Address,
                SupporterStatus = user.SupporterStatus
            };
        }
        else if (string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase))
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffId == userId, cancellationToken);
            if (staff == null)
            {
                throw new KeyNotFoundException("Staff not found.");
            }

            return new StaffProfileResponse
            {
                Id = staff.StaffId,
                FullName = staff.FullName,
                Email = staff.Email,
                PhoneNumber = staff.PhoneNumber,
                AvatarUrl = staff.AvatarUrl,
                CreatedAt = staff.CreatedAt,
                Status = staff.Status,
                EmailVerifiedAt = staff.EmailVerifiedAt,
                Position = staff.Position,
                StaffCode = staff.StaffCode,
                AssignedArea = staff.AssignedArea
            };
        }

        throw new ArgumentException("Unsupported login type.");
    }

    public async Task<ProfileResponse> UpdateProfileAsync(Guid userId, string loginType, string? fullName, string? phoneNumber, string? gender, DateOnly? dateOfBirth, string? address, Stream? avatarStream, string? avatarFileName, long avatarSizeBytes, CancellationToken cancellationToken = default)
    {
        string? newAvatarUrl = null;
        if (avatarStream != null && !string.IsNullOrWhiteSpace(avatarFileName))
        {
            var publicId = $"avatars/{userId}";
            newAvatarUrl = await _avatarStorage.UploadAsync(publicId, avatarStream, avatarFileName, null, avatarSizeBytes, cancellationToken);
        }

        if (string.Equals(loginType, AuthConstants.UserLoginType, StringComparison.OrdinalIgnoreCase))
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);
            if (user == null)
            {
                throw new KeyNotFoundException("User not found.");
            }

            if (!string.IsNullOrWhiteSpace(fullName)) user.FullName = fullName;
            if (phoneNumber != null) user.PhoneNumber = phoneNumber;
            if (gender != null) user.Gender = gender;
            if (dateOfBirth != null) user.DateOfBirth = dateOfBirth;
            if (address != null) user.Address = address;
            if (newAvatarUrl != null) user.AvatarUrl = newAvatarUrl;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
            return await GetProfileAsync(userId, loginType, cancellationToken);
        }
        else if (string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase))
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffId == userId, cancellationToken);
            if (staff == null)
            {
                throw new KeyNotFoundException("Staff not found.");
            }

            if (!string.IsNullOrWhiteSpace(fullName)) staff.FullName = fullName;
            if (phoneNumber != null) staff.PhoneNumber = phoneNumber;
            if (newAvatarUrl != null) staff.AvatarUrl = newAvatarUrl;

            _staffRepository.Update(staff);
            await _staffRepository.SaveChangesAsync(cancellationToken);
            return await GetProfileAsync(userId, loginType, cancellationToken);
        }

        throw new ArgumentException("Unsupported login type.");
    }
}
