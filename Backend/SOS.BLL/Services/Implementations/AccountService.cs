using SOS.BLL.DTOs.Account;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class AccountService : IAccountService
{
    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IPasswordHasher _passwordHasher;

    public AccountService(IUserRepository userRepository, IStaffRepository staffRepository, IPasswordHasher passwordHasher)
    {
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(
        string accountType,
        string? role,
        string? status,
        string? search,
        bool? ekyc,
        CancellationToken cancellationToken = default)
    {
        var result = new List<AccountResponse>();

        if (accountType.Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            var users = await _userRepository.GetUsersAsync(role, status, search, ekyc, cancellationToken);
            
            result.AddRange(users.Select(u => new AccountResponse
            {
                Id = u.AppUserId,
                Code = u.ConnectionCode,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.UserType,
                Status = u.Status,
                AccountType = "User",
                HasEkyc = u.EkycVerifications.Any(e => e.Status == "approved")
            }));
        }
        else if (accountType.Equals("staff", StringComparison.OrdinalIgnoreCase))
        {
            var staffs = await _staffRepository.GetStaffsAsync(role, status, search, cancellationToken);
            
            result.AddRange(staffs.Select(s => new AccountResponse
            {
                Id = s.StaffId,
                Code = s.StaffCode,
                FullName = s.FullName,
                Email = s.Email,
                Role = s.Position,
                Status = s.Status,
                AccountType = "Staff"
            }));
        }
        else
        {
            throw new ArgumentException("Invalid account type.");
        }

        return result;
    }

    public IQueryable<AccountResponse> GetAccountsQuery(string accountType)
    {
        if (accountType.Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            return _userRepository.GetUsersQuery().Select(u => new AccountResponse
            {
                Id = u.AppUserId,
                Code = u.ConnectionCode,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.UserType,
                Status = u.Status,
                AccountType = "User",
                HasEkyc = u.EkycVerifications.Any(e => e.Status == "approved")
            });
        }
        else if (accountType.Equals("staff", StringComparison.OrdinalIgnoreCase))
        {
            return _staffRepository.GetStaffsQuery().Select(s => new AccountResponse
            {
                Id = s.StaffId,
                Code = s.StaffCode,
                FullName = s.FullName,
                Email = s.Email,
                Role = s.Position,
                Status = s.Status,
                AccountType = "Staff"
            });
        }

        return Enumerable.Empty<AccountResponse>().AsQueryable();
    }

    public async Task<AccountDetailResponse?> GetAccountDetailAsync(
        string code,
        string accountType,
        CancellationToken cancellationToken = default)
    {
        if (accountType.Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            var user = await _userRepository.GetDetailByCodeAsync(code, cancellationToken);
            if (user == null) return null;

            var ekyc = user.EkycVerifications.OrderByDescending(e => e.SubmittedAt).FirstOrDefault();

            return new AccountDetailResponse
            {
                Id = user.AppUserId,
                AccountType = "User",
                Code = user.ConnectionCode,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Role = user.UserType,
                Status = user.Status,
                AvatarUrl = user.AvatarUrl,
                JoinedAt = user.CreatedAt,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                Address = user.Address,
                HasEkyc = ekyc != null,
                EkycStatus = ekyc?.Status,
                EkycDocumentReference = ekyc?.DocumentReference,
                EkycSubmittedAt = ekyc?.SubmittedAt,
                CredibilityScore = user.CredibilityScore,
                TasksDone = user.SupporterPerformance?.CompletedRescues,
                TasksResolved = user.SupporterPerformance?.CompletedRescues, // Usually resolved = completed in this context, or maybe need specific mapping
                AvgResponseSeconds = user.SupporterPerformance?.AverageResponseSeconds
            };
        }
        else if (accountType.Equals("staff", StringComparison.OrdinalIgnoreCase))
        {
            var staff = await _staffRepository.GetDetailByCodeAsync(code, cancellationToken);
            if (staff == null) return null;

            return new AccountDetailResponse
            {
                Id = staff.StaffId,
                AccountType = "Staff",
                Code = staff.StaffCode,
                FullName = staff.FullName,
                Email = staff.Email,
                PhoneNumber = staff.PhoneNumber,
                Role = staff.Position,
                Status = staff.Status,
                AvatarUrl = staff.AvatarUrl,
                JoinedAt = staff.CreatedAt,
                AssignedArea = staff.AssignedArea,
                HasEkyc = false // Staff do not undergo EKYC in this system
            };
        }

        throw new ArgumentException("Invalid account type.");
    }

    public async Task<bool> UpdateAccountBasicInfoAsync(string code, string accountType, UpdateAccountBasicInfoRequest request, CancellationToken cancellationToken = default)
    {
        if (accountType.Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.ConnectionCode == code, cancellationToken);
            if (user == null) return false;

            user.FullName = request.FullName;
            user.Email = request.Email;
            user.PhoneNumber = request.PhoneNumber;
            user.DateOfBirth = request.DateOfBirth;
            user.Gender = request.Gender;
            user.Address = request.Address;
            user.UpdatedAt = DateTime.UtcNow;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
            return true;
        }
        else if (accountType.Equals("staff", StringComparison.OrdinalIgnoreCase))
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffCode == code, cancellationToken);
            if (staff == null) return false;

            staff.FullName = request.FullName;
            staff.Email = request.Email;
            staff.PhoneNumber = request.PhoneNumber;
            staff.UpdatedAt = DateTime.UtcNow;

            _staffRepository.Update(staff);
            await _staffRepository.SaveChangesAsync(cancellationToken);
            return true;
        }

        return false;
    }

    public async Task<bool> UpdateAccountStatusAsync(string code, string accountType, UpdateAccountStatusRequest request, CancellationToken cancellationToken = default)
    {
        if (accountType.Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.ConnectionCode == code, cancellationToken);
            if (user == null) return false;

            user.Status = request.Status.ToLower();
            user.UpdatedAt = DateTime.UtcNow;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
            return true;
        }
        else if (accountType.Equals("staff", StringComparison.OrdinalIgnoreCase))
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffCode == code, cancellationToken);
            if (staff == null) return false;

            staff.Status = request.Status.ToLower();
            staff.UpdatedAt = DateTime.UtcNow;

            _staffRepository.Update(staff);
            await _staffRepository.SaveChangesAsync(cancellationToken);
            return true;
        }

        return false;
    }

    public async Task<bool> UpdateCredibilityScoreAsync(string code, UpdateCredibilityScoreRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.FirstOrDefaultAsync(u => u.ConnectionCode == code, cancellationToken);
        if (user == null) return false;

        user.CredibilityScore = request.Score;
        user.UpdatedAt = DateTime.UtcNow;

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<AccountDetailResponse> CreateAccountAsync(CreateAccountRequest request, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var hashedPassword = _passwordHasher.Hash(request.Password);

        if (request.AccountType.Equals("User", StringComparison.OrdinalIgnoreCase))
        {
            var newUser = new SOS.DAL.Entities.AppUser
            {
                AppUserId = Guid.NewGuid(),
                Email = request.Email,
                PhoneNumber = request.PhoneNumber,
                FullName = request.FullName,
                PasswordHash = hashedPassword,
                UserType = request.Role, 
                Status = "active", 
                ConnectionCode = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
                CreatedAt = now,
                UpdatedAt = now,
                ContentTemplate = "Tôi đang gặp nguy hiểm, xin hãy giúp đỡ!",
                CountdownSeconds = 5,
                AutoRecordEvidence = false,
                NotifyContacts = true,
                ShareLiveLocation = true,
                SosSettingsUpdatedAt = now,
                EmailVerifiedAt = now
            };

            await _userRepository.AddAsync(newUser, cancellationToken);
            await _userRepository.SaveChangesAsync(cancellationToken);

            return new AccountDetailResponse
            {
                Id = newUser.AppUserId,
                Code = newUser.ConnectionCode,
                FullName = newUser.FullName,
                Email = newUser.Email,
                PhoneNumber = newUser.PhoneNumber,
                Role = newUser.UserType,
                Status = newUser.Status,
                AccountType = "User",
                JoinedAt = newUser.CreatedAt
            };
        }
        else if (request.AccountType.Equals("Staff", StringComparison.OrdinalIgnoreCase))
        {
            var newStaff = new SOS.DAL.Entities.Staff
            {
                StaffId = Guid.NewGuid(),
                Email = request.Email,
                PhoneNumber = request.PhoneNumber,
                FullName = request.FullName,
                PasswordHash = hashedPassword,
                Position = request.Role, 
                Status = "active", 
                StaffCode = "STF-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
                CreatedAt = now,
                UpdatedAt = now,
                EmailVerifiedAt = now,
                MustChangePassword = false
            };

            await _staffRepository.AddAsync(newStaff, cancellationToken);
            await _staffRepository.SaveChangesAsync(cancellationToken);

            return new AccountDetailResponse
            {
                Id = newStaff.StaffId,
                Code = newStaff.StaffCode,
                FullName = newStaff.FullName,
                Email = newStaff.Email,
                PhoneNumber = newStaff.PhoneNumber,
                Role = newStaff.Position,
                Status = newStaff.Status,
                AccountType = "Staff",
                JoinedAt = newStaff.CreatedAt
            };
        }

        throw new ArgumentException("Invalid account type.");
    }
}
