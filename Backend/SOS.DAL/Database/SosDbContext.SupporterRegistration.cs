using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;
namespace SOS.DAL.Database;
public partial class SosDbContext
{
    private static void ConfigureSupporterRegistration(ModelBuilder builder)
    {
        var e = builder.Entity<SupporterRegistration>();
        e.ToTable("supporter_registration"); e.HasKey(x => x.RegistrationId);
        e.Property(x => x.RegistrationId).HasColumnName("registration_id").ValueGeneratedNever();
        e.Property(x => x.AppUserId).HasColumnName("app_user_id");
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(30).IsRequired();
        e.Property(x => x.Reason).HasColumnName("reason");
        e.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        e.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        e.Property(x => x.ReviewedByStaffId).HasColumnName("reviewed_by_staff_id");
        e.Property(x => x.RejectionReason).HasColumnName("rejection_reason");
        e.Property(x => x.ApplicationType).HasColumnName("application_type").HasMaxLength(30).IsRequired();
        e.Property(x => x.DemotionEventId).HasColumnName("demotion_event_id");
        e.Property(x => x.SupportPointsAtSubmission).HasColumnName("support_points_at_submission");
        e.Property(x => x.CredibilityScoreAtSubmission).HasColumnName("credibility_score_at_submission");
        e.Property(x => x.ReviewNote).HasColumnName("review_note");
        e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AppUserId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_supporter_registration_user");
        e.HasOne<Staff>().WithMany().HasForeignKey(x => x.ReviewedByStaffId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_supporter_registration_reviewer");
        e.HasIndex(x => x.AppUserId).IsUnique().HasFilter("status = 'pending'").HasDatabaseName("ux_supporter_registration_pending_user");
    }
}
