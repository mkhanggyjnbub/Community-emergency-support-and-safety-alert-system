using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;

namespace SOS.DAL.Database;

public partial class SosDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        ConfigureSupporterRegistration(modelBuilder);
        ConfigureEvidenceAccess(modelBuilder);
        modelBuilder.Entity<EkycVerification>(entity =>
        {
            entity.Property(verification => verification.DocumentFingerprint).HasColumnName("document_fingerprint");
            entity.HasIndex(verification => verification.DocumentFingerprint, "ux_ekyc_document_fingerprint")
                .IsUnique().HasFilter("document_fingerprint IS NOT NULL");
        });
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.Property(user => user.SupporterSuspendedUntil).HasColumnName("supporter_suspended_until");
            entity.HasIndex(user => user.SupporterSuspendedUntil, "ix_app_user_supporter_suspended_until")
                .HasFilter("supporter_suspended_until IS NOT NULL");
        });
        modelBuilder.Entity<Report>(entity =>
        {
            entity.Property(r => r.SosRequestId).HasColumnName("sos_request_id");
            entity.Property(r => r.ImageUrl).HasColumnName("image_url");
            entity.HasOne(r => r.SosRequest).WithMany().HasForeignKey(r => r.SosRequestId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_report_sos");
            entity.HasIndex(r => new { r.SosRequestId, r.CreatedAt, r.ReportId }, "ix_report_sos")
                .IsDescending(false, true, true).HasFilter("sos_request_id IS NOT NULL");
        });
        modelBuilder.Entity<AiAnalysisResult>(entity =>
        {
            entity.Property(item => item.ReportId).HasColumnName("report_id");
            entity.HasIndex(item => item.ReportId, "ux_ai_analysis_report_id").IsUnique()
                .HasFilter("report_id IS NOT NULL");
            entity.HasOne<Report>().WithMany().HasForeignKey(item => item.ReportId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("ai_analysis_result_report_id_fkey");
        });
        modelBuilder.Entity<AuthToken>().Property(t => t.UsedAt).IsConcurrencyToken();
        modelBuilder.Entity<AuthToken>().Property(t => t.AttemptCount).IsConcurrencyToken();
        modelBuilder.Entity<LoginDevice>().Property(d => d.RefreshTokenHash).IsConcurrencyToken();
        modelBuilder.Entity<LoginDevice>().Property(d => d.RevokedAt).IsConcurrencyToken();
        modelBuilder.Entity<Notification>().Property(n => n.LifecycleStatus).IsConcurrencyToken();
        modelBuilder.Entity<Notification>().Property(n => n.IsHiddenByCreator).IsConcurrencyToken();
    }
}
