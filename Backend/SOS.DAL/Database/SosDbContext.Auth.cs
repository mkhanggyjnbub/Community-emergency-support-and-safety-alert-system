using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;

namespace SOS.DAL.Database;

public partial class SosDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuthToken>().Property(t => t.UsedAt).IsConcurrencyToken();
        modelBuilder.Entity<AuthToken>().Property(t => t.AttemptCount).IsConcurrencyToken();
        modelBuilder.Entity<LoginDevice>().Property(d => d.RefreshTokenHash).IsConcurrencyToken();
        modelBuilder.Entity<LoginDevice>().Property(d => d.RevokedAt).IsConcurrencyToken();
        modelBuilder.Entity<Notification>().Property(n => n.LifecycleStatus).IsConcurrencyToken();
    }
}
