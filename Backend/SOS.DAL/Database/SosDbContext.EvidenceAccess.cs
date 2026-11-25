using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;

namespace SOS.DAL.Database;

public partial class SosDbContext
{
    private static void ConfigureEvidenceAccess(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EvidenceAccessRequest>(entity =>
        {
            entity.ToTable("evidence_access_request");
            entity.HasKey(x => x.EvidenceAccessRequestId).HasName("evidence_access_request_pkey");
            entity.Property(x => x.EvidenceAccessRequestId).HasColumnName("evidence_access_request_id");
            entity.Property(x => x.RequestedByStaffId).HasColumnName("requested_by_staff_id");
            entity.Property(x => x.TargetUserId).HasColumnName("target_user_id");
            entity.Property(x => x.TargetSosRequestId).HasColumnName("target_sos_request_id");
            entity.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000);
            entity.Property(x => x.ScopeType).HasColumnName("scope_type").HasMaxLength(20);
            entity.Property(x => x.RequestedPermissions).HasColumnName("requested_permissions").HasColumnType("text[]");
            entity.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsConcurrencyToken();
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.RequestExpiresAt).HasColumnName("request_expires_at");
            entity.Property(x => x.ApprovedAt).HasColumnName("approved_at");
            entity.Property(x => x.RejectedAt).HasColumnName("rejected_at");
            entity.HasIndex(x => new { x.TargetUserId, x.Status, x.CreatedAt }, "ix_evidence_access_request_user_status");
            entity.HasIndex(x => new { x.RequestedByStaffId, x.CreatedAt }, "ix_evidence_access_request_admin");
        });

        modelBuilder.Entity<EvidenceAccessRequestItem>(entity =>
        {
            entity.ToTable("evidence_access_request_item");
            entity.HasKey(x => x.EvidenceAccessRequestItemId).HasName("evidence_access_request_item_pkey");
            entity.Property(x => x.EvidenceAccessRequestItemId).HasColumnName("evidence_access_request_item_id");
            entity.Property(x => x.EvidenceAccessRequestId).HasColumnName("evidence_access_request_id");
            entity.Property(x => x.EvidenceId).HasColumnName("evidence_id");
            entity.HasIndex(x => new { x.EvidenceAccessRequestId, x.EvidenceId }, "ux_evidence_access_request_item").IsUnique();
            entity.HasOne(x => x.Request).WithMany(x => x.Items).HasForeignKey(x => x.EvidenceAccessRequestId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EvidenceAccessGrant>(entity =>
        {
            entity.ToTable("evidence_access_grant");
            entity.HasKey(x => x.EvidenceAccessGrantId).HasName("evidence_access_grant_pkey");
            entity.Property(x => x.EvidenceAccessGrantId).HasColumnName("evidence_access_grant_id");
            entity.Property(x => x.EvidenceAccessRequestId).HasColumnName("evidence_access_request_id");
            entity.Property(x => x.GrantedToStaffId).HasColumnName("granted_to_staff_id");
            entity.Property(x => x.TargetUserId).HasColumnName("target_user_id");
            entity.Property(x => x.Permissions).HasColumnName("permissions").HasColumnType("text[]");
            entity.Property(x => x.GrantedAt).HasColumnName("granted_at");
            entity.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            entity.Property(x => x.RevokedAt).HasColumnName("revoked_at");
            entity.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsConcurrencyToken();
            entity.HasIndex(x => x.EvidenceAccessRequestId, "ux_evidence_access_grant_request").IsUnique();
            entity.HasOne(x => x.Request).WithOne(x => x.Grant).HasForeignKey<EvidenceAccessGrant>(x => x.EvidenceAccessRequestId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EvidenceAccessAuditLog>(entity =>
        {
            entity.ToTable("evidence_access_audit_log");
            entity.HasKey(x => x.EvidenceAccessAuditLogId).HasName("evidence_access_audit_log_pkey");
            entity.Property(x => x.EvidenceAccessAuditLogId).HasColumnName("evidence_access_audit_log_id");
            entity.Property(x => x.EvidenceAccessRequestId).HasColumnName("evidence_access_request_id");
            entity.Property(x => x.EvidenceAccessGrantId).HasColumnName("evidence_access_grant_id");
            entity.Property(x => x.ActorAppUserId).HasColumnName("actor_app_user_id");
            entity.Property(x => x.ActorStaffId).HasColumnName("actor_staff_id");
            entity.Property(x => x.EvidenceId).HasColumnName("evidence_id");
            entity.Property(x => x.Action).HasColumnName("action").HasMaxLength(50);
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.Metadata).HasColumnName("metadata").HasColumnType("jsonb");
            entity.HasIndex(x => new { x.EvidenceAccessRequestId, x.CreatedAt }, "ix_evidence_access_audit_request");
            // These relationships let EF order principal inserts before audit rows in the same SaveChanges batch.
            entity.HasOne<EvidenceAccessRequest>().WithMany()
                .HasForeignKey(x => x.EvidenceAccessRequestId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<EvidenceAccessGrant>().WithMany()
                .HasForeignKey(x => x.EvidenceAccessGrantId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
