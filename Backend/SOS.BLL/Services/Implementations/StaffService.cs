using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Staff;

namespace SOS.BLL.Services.Implementations;

public sealed class StaffService : IStaffService
{
    private readonly IStaffRepository _staffRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _timeProvider;

    public StaffService(
        IStaffRepository staffRepository,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider)
    {
        _staffRepository = staffRepository;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<StaffAccountResponse>> GetAllAsync(
        CancellationToken cancellationToken = default) =>
        (await _staffRepository.GetAllAsync(cancellationToken))
            .OrderByDescending(staff => staff.CreatedAt)
            .Select(ToResponse)
            .ToArray();

    public async Task<StaffAccountResponse> GetByIdAsync(
        Guid staffId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(staffId, nameof(staffId));
        var staff = await _staffRepository.GetByIdAsync([staffId], cancellationToken)
            ?? throw new KeyNotFoundException("Staff account not found.");
        return ToResponse(staff);
    }

    public async Task<StaffAccountResponse> CreateAsync(
        Guid createdByStaffId,
        CreateStaffRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(createdByStaffId, nameof(createdByStaffId));
        ArgumentNullException.ThrowIfNull(request);

        var staffCode = RequireValue(request.StaffCode, nameof(request.StaffCode)).ToUpperInvariant();
        var email = RequireValue(request.Email, nameof(request.Email)).ToLowerInvariant();
        var fullName = RequireValue(request.FullName, nameof(request.FullName));
        var password = RequireValue(request.TemporaryPassword, nameof(request.TemporaryPassword));
        if (password.Length < 8)
            throw new ArgumentException("Temporary password must be at least 8 characters.", nameof(request));

        await EnsureUniqueAsync(staffCode, email, NormalizeOptional(request.PhoneNumber), null, cancellationToken);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var staff = new Staff
        {
            StaffId = Guid.NewGuid(),
            StaffCode = staffCode,
            Position = AccountConstants.NormalizeStaffPosition(request.Position),
            AssignedArea = NormalizeOptional(request.AssignedArea),
            CreatedByStaffId = createdByStaffId,
            MustChangePassword = true,
            Email = email,
            PhoneNumber = NormalizeOptional(request.PhoneNumber),
            FullName = fullName,
            Status = AccountConstants.ActiveStatus,
            PasswordHash = _passwordHasher.Hash(password),
            CreatedAt = now,
            UpdatedAt = now
        };

        await _staffRepository.AddAsync(staff, cancellationToken);
        await _staffRepository.SaveChangesAsync(cancellationToken);
        return ToResponse(staff);
    }

    public async Task<StaffAccountResponse> UpdateAsync(
        Guid actingStaffId,
        Guid staffId,
        UpdateStaffRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(actingStaffId, nameof(actingStaffId));
        ValidateId(staffId, nameof(staffId));
        ArgumentNullException.ThrowIfNull(request);

        var staff = await _staffRepository.GetByIdAsync([staffId], cancellationToken)
            ?? throw new KeyNotFoundException("Staff account not found.");
        var position = AccountConstants.NormalizeStaffPosition(request.Position);
        if (actingStaffId == staffId
            && !string.Equals(position, staff.Position, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Administrators cannot change their own position.");
        }

        var email = RequireValue(request.Email, nameof(request.Email)).ToLowerInvariant();
        var phoneNumber = NormalizeOptional(request.PhoneNumber);
        await EnsureUniqueAsync(staff.StaffCode, email, phoneNumber, staffId, cancellationToken);

        staff.Position = position;
        staff.AssignedArea = NormalizeOptional(request.AssignedArea);
        staff.Email = email;
        staff.PhoneNumber = phoneNumber;
        staff.FullName = RequireValue(request.FullName, nameof(request.FullName));
        staff.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
        _staffRepository.Update(staff);
        await _staffRepository.SaveChangesAsync(cancellationToken);
        return ToResponse(staff);
    }

    public async Task<StaffAccountResponse> UpdateStatusAsync(
        Guid actingStaffId,
        Guid staffId,
        string status,
        CancellationToken cancellationToken = default)
    {
        ValidateId(actingStaffId, nameof(actingStaffId));
        ValidateId(staffId, nameof(staffId));
        var normalizedStatus = AccountConstants.NormalizeStatus(status);
        if (actingStaffId == staffId
            && !string.Equals(normalizedStatus, AccountConstants.ActiveStatus, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Administrators cannot disable their own account.");
        }

        var staff = await _staffRepository.GetByIdAsync([staffId], cancellationToken)
            ?? throw new KeyNotFoundException("Staff account not found.");
        staff.Status = normalizedStatus;
        staff.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
        _staffRepository.Update(staff);
        await _staffRepository.SaveChangesAsync(cancellationToken);
        return ToResponse(staff);
    }

    private async Task EnsureUniqueAsync(
        string staffCode,
        string email,
        string? phoneNumber,
        Guid? excludedStaffId,
        CancellationToken cancellationToken)
    {
        if (await _staffRepository.ExistsAsync(
                staff => staff.StaffCode == staffCode
                    && (!excludedStaffId.HasValue || staff.StaffId != excludedStaffId.Value),
                cancellationToken))
            throw new InvalidOperationException("Staff code is already in use.");
        if (await _staffRepository.ExistsAsync(
                staff => staff.Email == email
                    && (!excludedStaffId.HasValue || staff.StaffId != excludedStaffId.Value),
                cancellationToken))
            throw new InvalidOperationException("Email is already in use.");
        if (phoneNumber is not null && await _staffRepository.ExistsAsync(
                staff => staff.PhoneNumber == phoneNumber
                    && (!excludedStaffId.HasValue || staff.StaffId != excludedStaffId.Value),
                cancellationToken))
            throw new InvalidOperationException("Phone number is already in use.");
    }

    private static void ValidateId(Guid id, string parameterName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("A staff ID is required.", parameterName);
    }

    private static string RequireValue(string value, string parameterName)
    {
        var normalized = value.Trim();
        return normalized.Length == 0
            ? throw new ArgumentException("A value is required.", parameterName)
            : normalized;
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static StaffAccountResponse ToResponse(Staff staff) => new()
    {
        StaffId = staff.StaffId,
        StaffCode = staff.StaffCode,
        Position = staff.Position,
        AssignedArea = staff.AssignedArea,
        CreatedByStaffId = staff.CreatedByStaffId,
        MustChangePassword = staff.MustChangePassword,
        Email = staff.Email,
        PhoneNumber = staff.PhoneNumber,
        FullName = staff.FullName,
        AvatarUrl = staff.AvatarUrl,
        Status = staff.Status,
        EmailVerifiedAt = staff.EmailVerifiedAt,
        CreatedAt = staff.CreatedAt,
        UpdatedAt = staff.UpdatedAt
    };
}
