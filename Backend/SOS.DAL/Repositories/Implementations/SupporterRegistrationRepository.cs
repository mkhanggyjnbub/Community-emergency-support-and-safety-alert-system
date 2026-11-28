using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
using SOS.DAL.Repositories.Interfaces;
namespace SOS.DAL.Repositories.Implementations;
public sealed class SupporterRegistrationRepository(SosDbContext db) : ISupporterRegistrationRepository
{
    public Task<SupporterRegistration?> LatestAsync(Guid userId, CancellationToken ct) => db.Set<SupporterRegistration>().AsNoTracking()
        .Where(r => r.AppUserId == userId).OrderByDescending(r => r.SubmittedAt).ThenByDescending(r => r.RegistrationId).FirstOrDefaultAsync(ct);
    public Task<bool> HasPendingAsync(Guid userId, CancellationToken ct) => db.Set<SupporterRegistration>().AnyAsync(r => r.AppUserId == userId && r.Status == "pending", ct);
    public void Add(SupporterRegistration registration) => db.Set<SupporterRegistration>().Add(registration);

    public Task<SupporterRegistration?> FindAsync(Guid id, bool tracked, CancellationToken ct) =>
        (tracked ? db.Set<SupporterRegistration>().AsQueryable() : db.Set<SupporterRegistration>().AsNoTracking()).FirstOrDefaultAsync(r => r.RegistrationId == id, ct);
    internal IQueryable<SupporterRegistrationInfo> Info() =>
        from r in db.Set<SupporterRegistration>().AsNoTracking()
        join u in db.AppUsers.AsNoTracking() on r.AppUserId equals u.AppUserId
        join s in db.Staff.AsNoTracking() on r.ReviewedByStaffId equals (Guid?)s.StaffId into staff
        from reviewer in staff.DefaultIfEmpty()
        join p in db.SupporterPerformances.AsNoTracking() on u.AppUserId equals p.SupporterUserId into performances
        from performance in performances.DefaultIfEmpty()
        select new SupporterRegistrationInfo {
            Registration = r, ApplicantName = u.FullName, Email = u.Email, Phone = u.PhoneNumber, Role = u.UserType, AccountStatus = u.Status,
            IsEkycVerified = u.EkycVerifications.Any(e => e.Status == "approved"), ReviewerName = reviewer == null ? null : reviewer.FullName,
            CredibilityScore = u.CredibilityScore,
            CurrentSupportPoints = performance == null ? null : performance.CurrentSupportPoints,
            LifecycleData = performance == null ? null : performance.LifecycleData
        };
    public Task<SupporterRegistrationInfo?> DetailAsync(Guid id, Guid? owner, CancellationToken ct) => Info()
        .FirstOrDefaultAsync(r => r.Registration.RegistrationId == id && (owner == null || r.Registration.AppUserId == owner), ct);
    public async Task<(IReadOnlyList<SupporterRegistrationInfo> Items, int Total)> ListAsync(string? status, string search, int page, int size, CancellationToken ct)
    {
        var query = Info();
        if (status != null) query = query.Where(x => x.Registration.Status == status);
        if (search.Length > 0) query = query.Where(x => x.ApplicantName.ToLower().Contains(search) || x.Email.ToLower().Contains(search));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.Registration.SubmittedAt)
            .ThenByDescending(x => x.Registration.RegistrationId)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return (items, total);
    }
}
