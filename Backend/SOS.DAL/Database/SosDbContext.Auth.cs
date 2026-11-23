using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;

namespace SOS.DAL.Database;

public partial class SosDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        ConfigureSupporterRegistration(modelBuilder);
        ConfigureEvidenceAccess(modelBuilder);
        modelBuilder.Entity<Report>(entity =>
        {
            entity.Property(r => r.SosRequestId).HasColumnName("sos_request_id");
            entity.Property(r => r.ImageUrl).HasColumnName("image_url");
            entity.HasOne(r => r.SosRequest).WithMany().HasForeignKey(r => r.SosRequestId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_report_sos");
            entity.HasIndex(r => new { r.SosRequestId, r.CreatedAt, r.ReportId }, "ix_report_sos")
                .IsDescending(false, true, true).HasFilter("sos_request_id IS NOT NULL");
        });
        modelBuilder.Entity<AuthToken>().Property(t => t.UsedAt).IsConcurrencyToken();
        modelBuilder.Entity<AuthToken>().Property(t => t.AttemptCount).IsConcurrencyToken();
        modelBuilder.Entity<LoginDevice>().Property(d => d.RefreshTokenHash).IsConcurrencyToken();
        modelBuilder.Entity<LoginDevice>().Property(d => d.RevokedAt).IsConcurrencyToken();
        modelBuilder.Entity<Notification>().Property(n => n.LifecycleStatus).IsConcurrencyToken();
    }
}
