using Microsoft.EntityFrameworkCore;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;

namespace SOS.API.Hubs;

/// <summary>Scoped to the DbContext; sends only invalidations after successful persistence.</summary>
public sealed class AccountChangeBuffer(IAccountRealtimePublisher publisher)
{
    private readonly HashSet<Guid> savingRegistrations = [], pendingRegistrations = [];
    private readonly HashSet<string> saving = [];
    private readonly HashSet<string> pending = [];
    private static readonly HashSet<string> UserFields =
        ["FullName", "Email", "UserType", "Status", "ConnectionCode", "PhoneNumber", "AvatarUrl", "SupporterStatus", "IsAvailableForSupport"];
    private static readonly HashSet<string> StaffFields =
        ["FullName", "Email", "Position", "Status", "StaffCode", "PhoneNumber", "AvatarUrl"];

    public void Capture(DbContext context)
    {
        saving.Clear(); savingRegistrations.Clear();
        context.ChangeTracker.DetectChanges();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            if (entry.Entity is SupporterRegistration registration) savingRegistrations.Add(registration.AppUserId);
            var type = entry.Entity switch { AppUser => "user", Staff => "staff", EkycVerification => "user", _ => null };
            if (type is null) continue;
            if (entry.State == EntityState.Modified && entry.Entity is not EkycVerification)
            {
                var fields = type == "user" ? UserFields : StaffFields;
                if (!entry.Properties.Any(p => p.IsModified && fields.Contains(p.Metadata.Name))) continue;
            }
            saving.Add(type);
        }
    }

    public async Task SavedAsync(bool hasTransaction)
    {
        pendingRegistrations.UnionWith(savingRegistrations); savingRegistrations.Clear();
        pending.UnionWith(saving);
        saving.Clear();
        if (!hasTransaction) await CommittedAsync();
    }

    public void SaveFailed() { saving.Clear(); savingRegistrations.Clear(); }
    public void RolledBack() { saving.Clear(); pending.Clear(); savingRegistrations.Clear(); pendingRegistrations.Clear(); }

    public async Task CommittedAsync()
    {
        var types = pending.ToArray();
        pending.Clear();
        var users = pendingRegistrations.ToArray(); pendingRegistrations.Clear();
        foreach (var userId in users) await publisher.PublishRegistrationChangedAsync(userId);
        foreach (var type in types) await publisher.PublishChangedAsync(type);
    }
}
