using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;
using SOS.Shared.Constants;

namespace SOS.DAL.Database;

public partial class SosDbContext : DbContext
{
    public SosDbContext(DbContextOptions<SosDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AiAnalysisResult> AiAnalysisResults { get; set; }

    public virtual DbSet<AdditionalRescueRequest> AdditionalRescueRequests { get; set; }

    public virtual DbSet<SosCompletionConfirmation> SosCompletionConfirmations { get; set; }

    public virtual DbSet<AiChatLog> AiChatLogs { get; set; }

    public virtual DbSet<AppUser> AppUsers { get; set; }

    public virtual DbSet<AuthToken> AuthTokens { get; set; }

    public virtual DbSet<Checkpoint> Checkpoints { get; set; }

    public virtual DbSet<Comment> Comments { get; set; }

    public virtual DbSet<Contact> Contacts { get; set; }

    public virtual DbSet<CredibilityHistory> CredibilityHistories { get; set; }

    public virtual DbSet<CredibilityCheckIn> CredibilityCheckIns { get; set; }

    public virtual DbSet<CredibilityRestrictionRule> CredibilityRestrictionRules { get; set; }

    public virtual DbSet<CredibilityRestrictionRuleHistory> CredibilityRestrictionRuleHistories { get; set; }

    public virtual DbSet<FeatureUsageEvent> FeatureUsageEvents { get; set; }

    public virtual DbSet<CredibilityRule> CredibilityRules { get; set; }

    public virtual DbSet<DangerZone> DangerZones { get; set; }

    public virtual DbSet<DangerZoneCheckpoint> DangerZoneCheckpoints { get; set; }

    public virtual DbSet<DangerousRoute> DangerousRoutes { get; set; }

    public virtual DbSet<EkycVerification> EkycVerifications { get; set; }

    public virtual DbSet<Evidence> Evidences { get; set; }

    public virtual DbSet<EvidenceAttachment> EvidenceAttachments { get; set; }

    public virtual DbSet<EvidenceFileDeletion> EvidenceFileDeletions { get; set; }

    public virtual DbSet<EvidencePassword> EvidencePasswords { get; set; }

    public virtual DbSet<EvidenceAccessRequest> EvidenceAccessRequests { get; set; }

    public virtual DbSet<EvidenceAccessRequestItem> EvidenceAccessRequestItems { get; set; }

    public virtual DbSet<EvidenceAccessGrant> EvidenceAccessGrants { get; set; }

    public virtual DbSet<EvidenceAccessAuditLog> EvidenceAccessAuditLogs { get; set; }

    public virtual DbSet<LoginDevice> LoginDevices { get; set; }

    public virtual DbSet<Notification> Notifications { get; set; }

    public virtual DbSet<NotificationRecipient> NotificationRecipients { get; set; }

    public virtual DbSet<Penalty> Penalties { get; set; }

    public virtual DbSet<PointRestoreRequest> PointRestoreRequests { get; set; }

    public virtual DbSet<Report> Reports { get; set; }

    public virtual DbSet<RescueRequest> RescueRequests { get; set; }

    public virtual DbSet<SafetyCircle> SafetyCircles { get; set; }

    public virtual DbSet<SafetyCircleMember> SafetyCircleMembers { get; set; }

    public virtual DbSet<SosExtensionDevice> SosExtensionDevices { get; set; }

    public virtual DbSet<SosRequest> SosRequests { get; set; }

    public virtual DbSet<SosShortcut> SosShortcuts { get; set; }

    public virtual DbSet<Staff> Staff { get; set; }

    public virtual DbSet<SupportPointHistory> SupportPointHistories { get; set; }

    public virtual DbSet<SupporterPerformance> SupporterPerformances { get; set; }

    public virtual DbSet<SupporterPresence> SupporterPresences { get; set; }

    public virtual DbSet<SystemActivityLog> SystemActivityLogs { get; set; }

    public virtual DbSet<ViolationBehavior> ViolationBehaviors { get; set; }

    public virtual DbSet<ViolationRecord> ViolationRecords { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("postgis");

        modelBuilder.Entity<AiAnalysisResult>(entity =>
        {
            entity.HasKey(e => e.AnalysisId).HasName("ai_analysis_result_pkey");

            entity.ToTable("ai_analysis_result");

            entity.HasIndex(e => new { e.ReviewStatus, e.CreatedAt }, "ix_ai_analysis_review_status");

            entity.Property(e => e.AnalysisId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("analysis_id");
            entity.Property(e => e.AnalysisType)
                .HasMaxLength(30)
                .HasColumnName("analysis_type");
            entity.Property(e => e.CheckpointId).HasColumnName("checkpoint_id");
            entity.Property(e => e.CommentId).HasColumnName("comment_id");
            entity.Property(e => e.ConfidenceScore)
                .HasPrecision(5, 4)
                .HasColumnName("confidence_score");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.ModelVersion)
                .HasMaxLength(100)
                .HasColumnName("model_version");
            entity.Property(e => e.ResultPayload)
                .HasColumnType("jsonb")
                .HasColumnName("result_payload");
            entity.Property(e => e.ReviewStatus)
                .HasMaxLength(30)
                .HasDefaultValueSql("'unreviewed'::character varying")
                .HasColumnName("review_status");
            entity.Property(e => e.ReviewedByStaffId).HasColumnName("reviewed_by_staff_id");
            entity.Property(e => e.RouteId).HasColumnName("route_id");
            entity.Property(e => e.TargetAppUserId).HasColumnName("target_app_user_id");
            entity.Property(e => e.TargetStaffId).HasColumnName("target_staff_id");
            entity.Property(e => e.ZoneId).HasColumnName("zone_id");

            entity.HasOne(d => d.Checkpoint).WithMany(p => p.AiAnalysisResults)
                .HasForeignKey(d => d.CheckpointId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ai_checkpoint");

            entity.HasOne(d => d.Comment).WithMany(p => p.AiAnalysisResults)
                .HasForeignKey(d => d.CommentId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ai_comment");

            entity.HasOne(d => d.ReviewedByStaff).WithMany(p => p.AiAnalysisResultReviewedByStaffs)
                .HasForeignKey(d => d.ReviewedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ai_reviewer");

            entity.HasOne(d => d.Route).WithMany(p => p.AiAnalysisResults)
                .HasForeignKey(d => d.RouteId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ai_route");

            entity.HasOne(d => d.TargetAppUser).WithMany(p => p.AiAnalysisResults)
                .HasForeignKey(d => d.TargetAppUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ai_target_user");

            entity.HasOne(d => d.TargetStaff).WithMany(p => p.AiAnalysisResultTargetStaffs)
                .HasForeignKey(d => d.TargetStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ai_target_staff");

            entity.HasOne(d => d.Zone).WithMany(p => p.AiAnalysisResults)
                .HasForeignKey(d => d.ZoneId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ai_zone");
        });

        modelBuilder.Entity<AiChatLog>(entity =>
        {
            entity.HasKey(e => e.AiChatLogId).HasName("ai_chat_log_pkey");

            entity.ToTable("ai_chat_log");

            entity.HasIndex(e => new { e.UserId, e.SessionKey, e.CreatedAt }, "ix_ai_chat_user_session");

            entity.Property(e => e.AiChatLogId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("ai_chat_log_id");
            entity.Property(e => e.AiResponse).HasColumnName("ai_response");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.ModelName)
                .HasMaxLength(150)
                .HasColumnName("model_name");
            entity.Property(e => e.SessionKey).HasColumnName("session_key");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.UserMessage).HasColumnName("user_message");

            entity.HasOne(d => d.User).WithMany(p => p.AiChatLogs)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("fk_ai_chat_user");
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(e => e.AppUserId).HasName("app_user_pkey");

            entity.ToTable("app_user", table =>
                table.HasCheckConstraint(
                    "ck_app_user_credibility_score",
                    "credibility_score BETWEEN 0 AND 100"));

            entity.HasIndex(e => e.ConnectionCode, "app_user_connection_code_key").IsUnique();

            entity.HasIndex(e => e.Email, "app_user_email_key").IsUnique();

            entity.HasIndex(e => e.GoogleSub, "app_user_google_sub_key").IsUnique();

            entity.HasIndex(e => e.PhoneNumber, "app_user_phone_number_key").IsUnique();

            entity.HasIndex(e => e.SupportLocation, "ix_app_user_available_support_location")
                .HasMethod("gist")
                .HasFilter("is_available_for_support = true AND support_location IS NOT NULL");

            entity.Property(e => e.AppUserId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("app_user_id");
            entity.Property(e => e.Address).HasColumnName("address");
            entity.Property(e => e.ProvinceCode).HasMaxLength(2).HasColumnName("province_code");
            entity.Property(e => e.CommuneCode).HasMaxLength(5).HasColumnName("commune_code");
            entity.Property(e => e.AutoRecordEvidence).HasColumnName("auto_record_evidence");
            entity.Property(e => e.AvatarUrl)
                .HasMaxLength(2048)
                .HasColumnName("avatar_url");
            entity.Property(e => e.ConnectionCode)
                .HasMaxLength(100)
                .HasColumnName("connection_code");
            entity.Property(e => e.ContentTemplate)
                .HasDefaultValueSql("''::text")
                .HasColumnName("content_template");
            entity.Property(e => e.CountdownSeconds)
                .HasDefaultValue(5)
                .HasColumnName("countdown_seconds");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.CredibilityScore).HasColumnName("credibility_score");
            entity.Property(e => e.DateOfBirth).HasColumnName("date_of_birth");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.EmailVerifiedAt).HasColumnName("email_verified_at");
            entity.Property(e => e.FullName)
                .HasMaxLength(150)
                .HasColumnName("full_name");
            entity.Property(e => e.Gender)
                .HasMaxLength(20)
                .HasColumnName("gender");
            entity.Property(e => e.GoogleSub)
                .HasMaxLength(255)
                .HasColumnName("google_sub");
            entity.Property(e => e.NotifyContacts)
                .HasDefaultValue(true)
                .HasColumnName("notify_contacts");
            entity.Property(e => e.NotifySafetyCircle)
                .HasDefaultValue(false)
                .HasColumnName("notify_safety_circle");
            entity.Property(e => e.UseContactSettings)
                .HasDefaultValue(true)
                .HasColumnName("use_contact_settings");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(60)
                .HasColumnName("password_hash");
            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(20)
                .HasColumnName("phone_number");
            entity.Property(e => e.SosSettingsUpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("sos_settings_updated_at");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.SuspendedFrom).HasColumnName("suspended_from");
            entity.Property(e => e.SuspendedUntil).HasColumnName("suspended_until");
            entity.Property(e => e.SuspensionIsPermanent)
                .HasDefaultValue(false)
                .HasColumnName("suspension_is_permanent");
            entity.Property(e => e.SupporterStatus)
                .HasMaxLength(30)
                .HasColumnName("supporter_status");
            entity.Property(e => e.IsAvailableForSupport)
                .HasDefaultValue(false)
                .HasColumnName("is_available_for_support");
            entity.Property(e => e.SupportLocation)
                .HasColumnType("geometry(Point,4326)")
                .HasColumnName("support_location");
            entity.Property(e => e.SupportLocationCapturedAt)
                .HasColumnName("support_location_captured_at");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");
            entity.Property(e => e.UserType)
                .HasMaxLength(30)
                .HasColumnName("user_type");
        });

        modelBuilder.Entity<AuthToken>(entity =>
        {
            entity.HasKey(e => e.TokenId).HasName("auth_token_pkey");

            entity.ToTable("auth_token");

            entity.HasIndex(e => e.TokenHash, "auth_token_token_hash_key").IsUnique();

            entity.HasIndex(e => e.ExpiresAt, "ix_auth_token_active_expiry").HasFilter("(used_at IS NULL)");

            entity.Property(e => e.TokenId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("token_id");
            entity.Property(e => e.AppUserId).HasColumnName("app_user_id");
            entity.Property(e => e.ContextId).HasColumnName("context_id");
            entity.Property(e => e.AttemptCount).HasColumnName("attempt_count");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.Purpose)
                .HasMaxLength(30)
                .HasColumnName("purpose");
            entity.Property(e => e.StaffId).HasColumnName("staff_id");
            entity.Property(e => e.TokenHash)
                .HasMaxLength(64)
                .HasColumnName("token_hash");
            entity.Property(e => e.UsedAt).HasColumnName("used_at");

            entity.HasOne(d => d.AppUser).WithMany(p => p.AuthTokens)
                .HasForeignKey(d => d.AppUserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_auth_token_user");

            entity.HasOne(d => d.Staff).WithMany(p => p.AuthTokens)
                .HasForeignKey(d => d.StaffId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_auth_token_staff");
        });

        modelBuilder.Entity<Checkpoint>(entity =>
        {
            entity.HasKey(e => e.CheckpointId).HasName("checkpoint_pkey");

            entity.ToTable("checkpoint");

            entity.HasIndex(e => e.Location, "ix_checkpoint_location").HasMethod("gist");

            entity.HasIndex(e => new { e.Status, e.RiskLevel }, "ix_checkpoint_status_risk");

            entity.HasIndex(e => new { e.Visibility, e.Status }, "ix_checkpoint_visibility_status");

            entity.HasIndex(e => e.ExpiresAt, "ix_checkpoint_expires_at");

            entity.HasIndex(e => e.ClientRequestId, "ux_checkpoint_client_request_id")
                .IsUnique()
                .HasFilter("client_request_id IS NOT NULL");

            entity.Property(e => e.CheckpointId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("checkpoint_id");
            entity.Property(e => e.CheckpointName)
                .HasMaxLength(150)
                .HasColumnName("checkpoint_name");
            entity.Property(e => e.ClientRequestId).HasColumnName("client_request_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedByAppUserId).HasColumnName("created_by_app_user_id");
            entity.Property(e => e.CreatedByStaffId).HasColumnName("created_by_staff_id");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.ImageFileName)
                .HasMaxLength(255)
                .HasColumnName("image_file_name");
            entity.Property(e => e.ImageOwnerId).HasColumnName("image_owner_id");
            entity.Property(e => e.Location)
                .HasColumnType("geometry(Point,4326)")
                .HasColumnName("location");
            entity.Property(e => e.ReviewedByStaffId).HasColumnName("reviewed_by_staff_id");
            entity.Property(e => e.RiskLevel)
                .HasMaxLength(30)
                .HasColumnName("risk_level");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.Visibility)
                .HasMaxLength(20)
                .HasDefaultValueSql("'public'::character varying")
                .HasColumnName("visibility");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.CreatedByAppUser).WithMany(p => p.Checkpoints)
                .HasForeignKey(d => d.CreatedByAppUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_checkpoint_user_creator");

            entity.HasOne(d => d.CreatedByStaff).WithMany(p => p.CheckpointCreatedByStaffs)
                .HasForeignKey(d => d.CreatedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_checkpoint_staff_creator");

            entity.HasOne(d => d.ReviewedByStaff).WithMany(p => p.CheckpointReviewedByStaffs)
                .HasForeignKey(d => d.ReviewedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_checkpoint_reviewer");
        });

        modelBuilder.Entity<Comment>(entity =>
        {
            entity.HasKey(e => e.CommentId).HasName("comment_pkey");

            entity.ToTable("comment");

            entity.HasIndex(e => new { e.CheckpointId, e.CreatedAt }, "ix_comment_checkpoint").IsDescending(false, true);

            entity.HasIndex(e => new { e.RouteId, e.CreatedAt }, "ix_comment_route").IsDescending(false, true);

            entity.HasIndex(e => new { e.ZoneId, e.CreatedAt }, "ix_comment_zone").IsDescending(false, true);

            entity.HasIndex(e => new { e.CheckpointId, e.Status, e.CreatedAt }, "ix_comment_checkpoint_published")
                .HasFilter("checkpoint_id IS NOT NULL AND status = 'published'")
                .IsDescending(false, false, true);

            entity.HasIndex(e => new { e.RouteId, e.Status, e.CreatedAt }, "ix_comment_route_published")
                .HasFilter("route_id IS NOT NULL AND status = 'published'")
                .IsDescending(false, false, true);

            entity.HasIndex(e => new { e.ZoneId, e.Status, e.CreatedAt }, "ix_comment_zone_published")
                .HasFilter("zone_id IS NOT NULL AND status = 'published'")
                .IsDescending(false, false, true);

            entity.Property(e => e.CommentId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("comment_id");
            entity.Property(e => e.AuthorUserId).HasColumnName("author_user_id");
            entity.Property(e => e.CheckpointId).HasColumnName("checkpoint_id");
            entity.Property(e => e.Content).HasColumnName("content");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.ParentCommentId).HasColumnName("parent_comment_id");
            entity.Property(e => e.RouteId).HasColumnName("route_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'published'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");
            entity.Property(e => e.ZoneId).HasColumnName("zone_id");

            entity.HasOne(d => d.AuthorUser).WithMany(p => p.Comments)
                .HasForeignKey(d => d.AuthorUserId)
                .HasConstraintName("fk_comment_author");

            entity.HasOne(d => d.Checkpoint).WithMany(p => p.Comments)
                .HasForeignKey(d => d.CheckpointId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_comment_checkpoint");

            entity.HasOne(d => d.ParentComment).WithMany(p => p.InverseParentComment)
                .HasForeignKey(d => d.ParentCommentId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_comment_parent");

            entity.HasOne(d => d.Route).WithMany(p => p.Comments)
                .HasForeignKey(d => d.RouteId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_comment_route");

            entity.HasOne(d => d.Zone).WithMany(p => p.Comments)
                .HasForeignKey(d => d.ZoneId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_comment_zone");
        });

        modelBuilder.Entity<Contact>(entity =>
        {
            entity.HasKey(e => e.ContactId).HasName("contact_pkey");

            entity.ToTable("contact");

            entity.HasIndex(e => new { e.OwnerUserId, e.PriorityOrder }, "ix_contact_owner_priority");

            entity.Property(e => e.ContactId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("contact_id");
            entity.Property(e => e.ContactName)
                .HasMaxLength(150)
                .HasColumnName("contact_name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.LinkedUserId).HasColumnName("linked_user_id");
            entity.Property(e => e.NotifyOnSos)
                .HasDefaultValue(true)
                .HasColumnName("notify_on_sos");
            entity.Property(e => e.SmsEnabled)
                .HasDefaultValue(false)
                .HasColumnName("sms_enabled");
            entity.Property(e => e.CallEnabled)
                .HasDefaultValue(false)
                .HasColumnName("call_enabled");
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(20)
                .HasColumnName("phone_number");
            entity.Property(e => e.PriorityOrder).HasColumnName("priority_order");
            entity.Property(e => e.ShareLocation)
                .HasDefaultValue(true)
                .HasColumnName("share_location");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.LinkedUser).WithMany(p => p.ContactLinkedUsers)
                .HasForeignKey(d => d.LinkedUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_contact_linked_user");

            entity.HasOne(d => d.OwnerUser).WithMany(p => p.ContactOwnerUsers)
                .HasForeignKey(d => d.OwnerUserId)
                .HasConstraintName("fk_contact_owner");
        });

        modelBuilder.Entity<CredibilityHistory>(entity =>
        {
            entity.HasKey(e => e.HistoryId).HasName("credibility_history_pkey");

            entity.ToTable("credibility_history");

            entity.HasIndex(e => e.IdempotencyKey, "credibility_history_idempotency_key_key").IsUnique();

            entity.HasIndex(e => new { e.UserId, e.CreatedAt }, "ix_cred_history_user_created").IsDescending(false, true);

            entity.Property(e => e.HistoryId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("history_id");
            entity.Property(e => e.BalanceAfter).HasColumnName("balance_after");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.IdempotencyKey).HasColumnName("idempotency_key");
            entity.Property(e => e.PointDelta).HasColumnName("point_delta");
            entity.Property(e => e.Reason).HasColumnName("reason");
            entity.Property(e => e.RuleId).HasColumnName("rule_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.ViolationRecordId).HasColumnName("violation_record_id");

            entity.HasOne(d => d.Rule).WithMany(p => p.CredibilityHistories)
                .HasForeignKey(d => d.RuleId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_cred_history_rule");

            entity.HasOne(d => d.User).WithMany(p => p.CredibilityHistories)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_cred_history_user");

            entity.HasOne(d => d.ViolationRecord).WithMany(p => p.CredibilityHistories)
                .HasForeignKey(d => d.ViolationRecordId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_cred_history_violation");
        });

        modelBuilder.Entity<CredibilityCheckIn>(entity =>
        {
            entity.HasKey(e => e.CheckInId).HasName("credibility_check_in_pkey");
            entity.ToTable("credibility_check_in");
            entity.HasIndex(e => new { e.UserId, e.CheckInDate }, "ux_credibility_check_in_user_date")
                .IsUnique();
            entity.Property(e => e.CheckInId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("check_in_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.CheckInDate).HasColumnName("check_in_date");
            entity.Property(e => e.StreakDays).HasColumnName("streak_days");
            entity.Property(e => e.RewardPoints).HasColumnName("reward_points");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_credibility_check_in_user");
        });

        modelBuilder.Entity<CredibilityRestrictionRule>(entity =>
        {
            entity.HasKey(e => e.RestrictionRuleId).HasName("credibility_restriction_rule_pkey");

            entity.ToTable("credibility_restriction_rule");

            entity.Property(e => e.RestrictionRuleId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("restriction_rule_id");
            entity.Property(e => e.ActionCode)
                .HasMaxLength(100)
                .HasColumnName("action_code");
            entity.Property(e => e.AccessType)
                .HasMaxLength(20)
                .HasDefaultValue("ALLOW")
                .HasColumnName("access_type");
            entity.Property(e => e.MaxUsage).HasColumnName("max_usage");
            entity.Property(e => e.WindowMinutes).HasColumnName("window_minutes");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.MaxScore).HasColumnName("max_score");
            entity.Property(e => e.MinScore).HasColumnName("min_score");
            entity.Property(e => e.EffectiveFrom)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("effective_from");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.RestrictionName)
                .HasMaxLength(150)
                .HasColumnName("restriction_name");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedByStaffId).HasColumnName("updated_by_staff_id");
            entity.Property(e => e.Version)
                .HasDefaultValue(1)
                .IsConcurrencyToken()
                .HasColumnName("version");

            entity.HasIndex(e => new { e.ActionCode, e.MinScore, e.MaxScore }, "uq_credibility_restriction_rule_scope")
                .IsUnique();
            entity.HasIndex(e => new { e.ActionCode, e.IsActive, e.EffectiveFrom }, "ix_credibility_restriction_rule_effective");

            entity.HasOne(d => d.UpdatedByStaff).WithMany(p => p.CredibilityRestrictionRules)
                .HasForeignKey(d => d.UpdatedByStaffId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_restriction_updater");
        });

        modelBuilder.Entity<CredibilityRestrictionRuleHistory>(entity =>
        {
            entity.HasKey(e => e.HistoryId).HasName("credibility_restriction_rule_history_pkey");
            entity.ToTable("credibility_restriction_rule_history");
            entity.Property(e => e.HistoryId).HasDefaultValueSql("uuidv7()").HasColumnName("history_id");
            entity.Property(e => e.RestrictionRuleId).HasColumnName("restriction_rule_id");
            entity.Property(e => e.UpdatedByStaffId).HasColumnName("updated_by_staff_id");
            entity.Property(e => e.PreviousVersion).HasColumnName("previous_version");
            entity.Property(e => e.NewVersion).HasColumnName("new_version");
            entity.Property(e => e.OldValues).HasColumnType("jsonb").HasColumnName("old_values");
            entity.Property(e => e.NewValues).HasColumnType("jsonb").HasColumnName("new_values");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("clock_timestamp()").HasColumnName("created_at");
            entity.Property(e => e.NotificationId).HasColumnName("notification_id");
            entity.HasIndex(e => new { e.RestrictionRuleId, e.NewVersion }, "uq_credibility_restriction_history_version").IsUnique();
            entity.HasOne(e => e.RestrictionRule).WithMany().HasForeignKey(e => e.RestrictionRuleId).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_restriction_history_rule");
            entity.HasOne(e => e.UpdatedByStaff).WithMany().HasForeignKey(e => e.UpdatedByStaffId).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_restriction_history_staff");
            entity.HasOne(e => e.Notification).WithMany().HasForeignKey(e => e.NotificationId).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_restriction_history_notification");
        });

        modelBuilder.Entity<FeatureUsageEvent>(entity =>
        {
            entity.HasKey(e => e.UsageEventId).HasName("feature_usage_event_pkey");
            entity.ToTable("feature_usage_event");
            entity.Property(e => e.UsageEventId).HasDefaultValueSql("uuidv7()").HasColumnName("usage_event_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.FeatureCode).HasMaxLength(100).HasColumnName("feature_code");
            entity.Property(e => e.RequestId).HasMaxLength(200).HasColumnName("request_id");
            entity.Property(e => e.Status).HasMaxLength(20).HasDefaultValue("reserved").HasColumnName("status");
            entity.Property(e => e.OccurredAt).HasColumnName("occurred_at");
            entity.Property(e => e.ReservationExpiresAt).HasColumnName("reservation_expires_at");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("clock_timestamp()").HasColumnName("created_at");
            entity.HasIndex(e => new { e.UserId, e.FeatureCode, e.RequestId }, "uq_feature_usage_request").IsUnique();
            entity.HasIndex(e => new { e.UserId, e.FeatureCode, e.OccurredAt }, "ix_feature_usage_sliding_window");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_feature_usage_user");
        });

        modelBuilder.Entity<CredibilityRule>(entity =>
        {
            entity.HasKey(e => e.RuleId).HasName("credibility_rule_pkey");

            entity.ToTable("credibility_rule");

            entity.Property(e => e.RuleId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("rule_id");
            entity.Property(e => e.CreatedByStaffId).HasColumnName("created_by_staff_id");
            entity.Property(e => e.DailyPointLimit).HasColumnName("daily_point_limit");
            entity.Property(e => e.EventType)
                .HasMaxLength(30)
                .HasColumnName("event_type");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.MaxOccurrencesPerDay).HasColumnName("max_occurrences_per_day");
            entity.Property(e => e.PointDelta).HasColumnName("point_delta");
            entity.Property(e => e.RuleName)
                .HasMaxLength(150)
                .HasColumnName("rule_name");
            entity.Property(e => e.ThresholdValue)
                .HasPrecision(12, 2)
                .HasColumnName("threshold_value");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.CreatedByStaff).WithMany(p => p.CredibilityRules)
                .HasForeignKey(d => d.CreatedByStaffId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_cred_rule_creator");
        });

        modelBuilder.Entity<DangerZone>(entity =>
        {
            entity.HasKey(e => e.ZoneId).HasName("danger_zone_pkey");

            entity.ToTable("danger_zone");

            entity.HasIndex(e => e.BoundaryGeometry, "ix_zone_geometry").HasMethod("gist");

            entity.HasIndex(e => new { e.Status, e.RiskLevel }, "ix_zone_status_risk");

            entity.HasIndex(e => e.ExpiresAt, "ix_zone_active_expiry")
                .HasFilter("(status = 'approved')");

            entity.Property(e => e.ZoneId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("zone_id");
            entity.Property(e => e.BoundaryGeometry)
                .HasColumnType("geometry(Polygon,4326)")
                .HasColumnName("boundary_geometry");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedByStaffId).HasColumnName("created_by_staff_id");
            entity.Property(e => e.CreatedType)
                .HasMaxLength(30)
                .HasColumnName("created_type");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.RiskLevel)
                .HasMaxLength(30)
                .HasColumnName("risk_level");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");
            entity.Property(e => e.ZoneName)
                .HasMaxLength(150)
                .HasColumnName("zone_name");

            entity.HasOne(d => d.CreatedByStaff).WithMany(p => p.DangerZones)
                .HasForeignKey(d => d.CreatedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_zone_creator");
        });

        modelBuilder.Entity<DangerZoneCheckpoint>(entity =>
        {
            entity.HasKey(e => e.DangerZoneCheckpointId).HasName("danger_zone_checkpoint_pkey");

            entity.ToTable("danger_zone_checkpoint");

            entity.HasIndex(e => new { e.DangerZoneId, e.CheckpointId }, "danger_zone_checkpoint_danger_zone_id_checkpoint_id_key").IsUnique();

            entity.Property(e => e.DangerZoneCheckpointId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("danger_zone_checkpoint_id");
            entity.Property(e => e.CheckpointId).HasColumnName("checkpoint_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.DangerZoneId).HasColumnName("danger_zone_id");

            entity.HasOne(d => d.Checkpoint).WithMany(p => p.DangerZoneCheckpoints)
                .HasForeignKey(d => d.CheckpointId)
                .HasConstraintName("fk_zone_checkpoint_checkpoint");

            entity.HasOne(d => d.DangerZone).WithMany(p => p.DangerZoneCheckpoints)
                .HasForeignKey(d => d.DangerZoneId)
                .HasConstraintName("fk_zone_checkpoint_zone");
        });

        modelBuilder.Entity<DangerousRoute>(entity =>
        {
            entity.HasKey(e => e.RouteId).HasName("dangerous_route_pkey");

            entity.ToTable("dangerous_route");

            entity.HasIndex(e => e.PathGeometry, "ix_route_geometry").HasMethod("gist");

            entity.HasIndex(e => new { e.Status, e.RiskLevel }, "ix_route_status_risk");

            entity.HasIndex(e => new { e.Visibility, e.Status }, "ix_route_visibility_status");

            entity.HasIndex(e => e.ExpiresAt, "ix_route_active_expiry")
                .HasFilter("(status = 'approved')");

            entity.Property(e => e.RouteId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("route_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedByAppUserId).HasColumnName("created_by_app_user_id");
            entity.Property(e => e.CreatedByStaffId).HasColumnName("created_by_staff_id");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.ImageFileName)
                .HasMaxLength(255)
                .HasColumnName("image_file_name");
            entity.Property(e => e.ImageOwnerId).HasColumnName("image_owner_id");
            entity.Property(e => e.PathGeometry)
                .HasColumnType("geometry(LineString,4326)")
                .HasColumnName("path_geometry");
            entity.Property(e => e.ReviewedByStaffId).HasColumnName("reviewed_by_staff_id");
            entity.Property(e => e.RiskLevel)
                .HasMaxLength(30)
                .HasColumnName("risk_level");
            entity.Property(e => e.RouteName)
                .HasMaxLength(150)
                .HasColumnName("route_name");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.Visibility)
                .HasMaxLength(20)
                .HasDefaultValueSql("'public'::character varying")
                .HasColumnName("visibility");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.CreatedByAppUser).WithMany(p => p.DangerousRoutes)
                .HasForeignKey(d => d.CreatedByAppUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_route_user_creator");

            entity.HasOne(d => d.CreatedByStaff).WithMany(p => p.DangerousRouteCreatedByStaffs)
                .HasForeignKey(d => d.CreatedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_route_staff_creator");

            entity.HasOne(d => d.ReviewedByStaff).WithMany(p => p.DangerousRouteReviewedByStaffs)
                .HasForeignKey(d => d.ReviewedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_route_reviewer");
        });

        modelBuilder.Entity<EkycVerification>(entity =>
        {
            entity.HasKey(e => e.VerificationId).HasName("ekyc_verification_pkey");

            entity.ToTable("ekyc_verification");

            entity.HasIndex(e => new { e.AppUserId, e.Status }, "ix_ekyc_user_status");

            entity.Property(e => e.VerificationId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("verification_id");
            entity.Property(e => e.AppUserId).HasColumnName("app_user_id");
            entity.Property(e => e.DocumentReference).HasColumnName("document_reference");
            entity.Property(e => e.ProviderReference)
                .HasMaxLength(255)
                .HasColumnName("provider_reference");
            entity.Property(e => e.RejectionReason).HasColumnName("rejection_reason");
            entity.Property(e => e.ReviewedAt).HasColumnName("reviewed_at");
            entity.Property(e => e.ReviewedByStaffId).HasColumnName("reviewed_by_staff_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasColumnName("status");
            entity.Property(e => e.SubmittedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("submitted_at");

            entity.HasOne(d => d.AppUser).WithMany(p => p.EkycVerifications)
                .HasForeignKey(d => d.AppUserId)
                .HasConstraintName("fk_ekyc_user");

            entity.HasOne(d => d.ReviewedByStaff).WithMany(p => p.EkycVerifications)
                .HasForeignKey(d => d.ReviewedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_ekyc_reviewer");
        });

        modelBuilder.Entity<Evidence>(entity =>
        {
            entity.HasKey(e => e.EvidenceId).HasName("evidence_pkey");

            entity.ToTable("evidence", tb =>
            {
                tb.HasCheckConstraint("ck_evidence_version_number", "version_number > 0");
                tb.HasCheckConstraint("ck_evidence_version_status", "version_status IN ('ACTIVE', 'HIDDEN')");
            });

            entity.HasIndex(e => new { e.EvidenceGroupId, e.VersionNumber }, "uq_evidence_group_version").IsUnique();

            entity.HasIndex(e => e.EvidenceGroupId, "uq_evidence_one_active_version")
                .IsUnique()
                .HasFilter("version_status = 'ACTIVE'");

            entity.HasIndex(e => new { e.OwnerUserId, e.CreatedAt }, "ix_evidence_owner").IsDescending(false, true);

            entity.HasIndex(e => e.SosRequestId, "ix_evidence_sos");

            entity.Property(e => e.EvidenceId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("evidence_id");
            entity.Property(e => e.EvidenceGroupId).HasColumnName("evidence_group_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.Property(e => e.HiddenAt).HasColumnName("hidden_at");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.EvidenceTitle)
                .HasMaxLength(150)
                .HasColumnName("evidence_title");
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.SosRequestId).HasColumnName("sos_request_id");
            entity.Property(e => e.VersionNumber)
                .HasDefaultValue(1)
                .HasColumnName("version_number");
            entity.Property(e => e.VersionStatus)
                .HasMaxLength(20)
                .HasDefaultValue("ACTIVE")
                .HasColumnName("version_status");

            entity.HasOne(d => d.OwnerUser).WithMany(p => p.Evidences)
                .HasForeignKey(d => d.OwnerUserId)
                .HasConstraintName("fk_evidence_owner");

            entity.HasOne(d => d.SosRequest).WithMany(p => p.Evidences)
                .HasForeignKey(d => d.SosRequestId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_evidence_sos");
        });

        modelBuilder.Entity<EvidenceAttachment>(entity =>
        {
            entity.HasKey(e => e.EvidenceAttachmentId)
                .HasName("evidence_attachment_pkey");

            entity.ToTable("evidence_attachment", tb =>
            {
                tb.HasCheckConstraint(
                    "ck_evidence_attachment_media_type",
                    "media_type IN ('image', 'video', 'audio')");
                tb.HasCheckConstraint(
                    "ck_evidence_attachment_file_size",
                    "file_size_bytes > 0 AND file_size_bytes <= 20971520");
                tb.HasCheckConstraint(
                    "ck_evidence_attachment_sort_order",
                    "sort_order BETWEEN 1 AND 5");
            });

            entity.HasIndex(e => new { e.EvidenceId, e.SortOrder },
                "uq_evidence_attachment_sort_order").IsUnique();
            entity.HasIndex(e => e.EvidenceId, "uq_evidence_attachment_one_audio")
                .IsUnique()
                .HasFilter("media_type = 'audio'");

            entity.Property(e => e.EvidenceAttachmentId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("evidence_attachment_id");
            entity.Property(e => e.EvidenceId).HasColumnName("evidence_id");
            entity.Property(e => e.MediaType)
                .HasMaxLength(20)
                .HasColumnName("media_type");
            entity.Property(e => e.FileUrl)
                .HasMaxLength(2048)
                .HasColumnName("file_url");
            entity.Property(e => e.FileSizeBytes).HasColumnName("file_size_bytes");
            entity.Property(e => e.CapturedAt).HasColumnName("captured_at");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");

            entity.HasOne(e => e.Evidence)
                .WithMany(e => e.Attachments)
                .HasForeignKey(e => e.EvidenceId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_evidence_attachment_evidence");
        });

        modelBuilder.Entity<EvidenceFileDeletion>(entity =>
        {
            entity.ToTable("evidence_file_deletion");
            entity.HasKey(e => new { e.OwnerUserId, e.FileName });
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.FileName).HasMaxLength(128).HasColumnName("file_name");
            entity.Property(e => e.QueuedAt).HasColumnName("queued_at");
        });

        modelBuilder.Entity<EvidencePassword>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("evidence_password_pkey");

            entity.ToTable("evidence_password");

            entity.Property(e => e.UserId)
                .ValueGeneratedNever()
                .HasColumnName("user_id");
            entity.Property(e => e.FailedAttemptCount).HasColumnName("failed_attempt_count");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(false)
                .HasColumnName("is_enabled");
            entity.Property(e => e.LockedUntil).HasColumnName("locked_until");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(60)
                .HasColumnName("password_hash");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.User).WithOne(p => p.EvidencePassword)
                .HasForeignKey<EvidencePassword>(d => d.UserId)
                .HasConstraintName("fk_evidence_password_user");
        });

        modelBuilder.Entity<LoginDevice>(entity =>
        {
            entity.HasKey(e => e.LoginDeviceId).HasName("login_device_pkey");

            entity.ToTable("login_device");

            entity.HasIndex(e => e.StaffId, "ix_login_device_staff").HasFilter("(revoked_at IS NULL)");

            entity.HasIndex(e => e.AppUserId, "ix_login_device_user").HasFilter("(revoked_at IS NULL)");

            entity.HasIndex(e => e.RefreshTokenHash, "login_device_refresh_token_hash_key").IsUnique();

            entity.Property(e => e.LoginDeviceId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("login_device_id");
            entity.Property(e => e.AppUserId).HasColumnName("app_user_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.DeviceIdentifier).HasColumnName("device_identifier");
            entity.Property(e => e.DeviceName)
                .HasMaxLength(150)
                .HasColumnName("device_name");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.IpAddress).HasColumnName("ip_address");
            entity.Property(e => e.LastSeenAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("last_seen_at");
            entity.Property(e => e.Platform)
                .HasMaxLength(20)
                .HasColumnName("platform");
            entity.Property(e => e.RefreshTokenHash)
                .HasMaxLength(64)
                .HasColumnName("refresh_token_hash");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.Property(e => e.PushToken).HasMaxLength(4096).HasColumnName("push_token");
            entity.Property(e => e.PushTokenUpdatedAt).HasColumnName("push_token_updated_at");
            entity.Property(e => e.StaffId).HasColumnName("staff_id");

            entity.HasOne(d => d.AppUser).WithMany(p => p.LoginDevices)
                .HasForeignKey(d => d.AppUserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_login_device_user");

            entity.HasOne(d => d.Staff).WithMany(p => p.LoginDevices)
                .HasForeignKey(d => d.StaffId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_login_device_staff");
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(e => e.NotificationId).HasName("notification_pkey");

            entity.ToTable("notification");

            entity.HasIndex(e => e.ExpiresAt, "ix_notification_expiry");
            entity.HasIndex(e => new { e.LifecycleStatus, e.ScheduledAt }, "ix_notification_scheduled_due");

            entity.Property(e => e.NotificationId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("notification_id");
            entity.Property(e => e.Content).HasColumnName("content");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedByAppUserId).HasColumnName("created_by_app_user_id");
            entity.Property(e => e.CreatedByStaffId).HasColumnName("created_by_staff_id");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.LifecycleStatus).HasMaxLength(20).HasDefaultValue("sent").HasColumnName("lifecycle_status");
            entity.Property(e => e.TargetAudiences).HasColumnType("text[]").HasColumnName("target_audiences");
            entity.Property(e => e.RecipientScope).HasMaxLength(20).HasDefaultValue("all").HasColumnName("recipient_scope");
            entity.Property(e => e.ProvinceCode).HasMaxLength(2).HasColumnName("province_code");
            entity.Property(e => e.CommuneCode).HasMaxLength(5).HasColumnName("commune_code");
            entity.Property(e => e.ScheduledAt).HasColumnName("scheduled_at");
            entity.Property(e => e.ProcessingStartedAt).HasColumnName("processing_started_at");
            entity.Property(e => e.SentAt).HasColumnName("sent_at");
            entity.Property(e => e.FailedAt).HasColumnName("failed_at");
            entity.Property(e => e.FailureReason).HasMaxLength(1000).HasColumnName("failure_reason");
            entity.Property(e => e.DeliveryAttempts).HasDefaultValue(0).HasColumnName("delivery_attempts");
            entity.Property(e => e.IsHiddenByCreator).HasColumnName("is_hidden_by_creator");
            entity.Property(e => e.NotificationType)
                .HasMaxLength(30)
                .HasColumnName("notification_type");
            entity.Property(e => e.TargetId).HasColumnName("target_id");
            entity.Property(e => e.TargetType)
                .HasMaxLength(30)
                .HasColumnName("target_type");
            entity.Property(e => e.Title)
                .HasMaxLength(150)
                .HasColumnName("title");

            entity.HasOne(d => d.CreatedByAppUser).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.CreatedByAppUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_notification_app_creator");

            entity.HasOne(d => d.CreatedByStaff).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.CreatedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_notification_staff_creator");
        });

        modelBuilder.Entity<NotificationRecipient>(entity =>
        {
            entity.HasKey(e => e.RecipientId).HasName("notification_recipient_pkey");

            entity.ToTable("notification_recipient");

            entity.HasIndex(e => e.AppUserId, "ix_recipient_app_unread").HasFilter("((read_at IS NULL) AND (is_hidden = false))");

            entity.HasIndex(e => e.StaffId, "ix_recipient_staff_unread").HasFilter("((read_at IS NULL) AND (is_hidden = false))");

            entity.HasIndex(e => new { e.NotificationId, e.AppUserId }, "notification_recipient_notification_id_app_user_id_key").IsUnique();

            entity.HasIndex(e => new { e.NotificationId, e.StaffId }, "notification_recipient_notification_id_staff_id_key").IsUnique();

            entity.Property(e => e.RecipientId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("recipient_id");
            entity.Property(e => e.AppUserId).HasColumnName("app_user_id");
            entity.Property(e => e.DeliveredAt).HasColumnName("delivered_at");
            entity.Property(e => e.DeliveryStatus)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("delivery_status");
            entity.Property(e => e.IsHidden).HasColumnName("is_hidden");
            entity.Property(e => e.LastError).HasMaxLength(1000).HasColumnName("last_error");
            entity.Property(e => e.NotificationId).HasColumnName("notification_id");
            entity.Property(e => e.ReadAt).HasColumnName("read_at");
            entity.Property(e => e.StaffId).HasColumnName("staff_id");

            entity.HasOne(d => d.AppUser).WithMany(p => p.NotificationRecipients)
                .HasForeignKey(d => d.AppUserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_recipient_app_user");

            entity.HasOne(d => d.Notification).WithMany(p => p.NotificationRecipients)
                .HasForeignKey(d => d.NotificationId)
                .HasConstraintName("fk_recipient_notification");

            entity.HasOne(d => d.Staff).WithMany(p => p.NotificationRecipients)
                .HasForeignKey(d => d.StaffId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_recipient_staff");
        });

        modelBuilder.Entity<Penalty>(entity =>
        {
            entity.HasKey(e => e.PenaltyId).HasName("penalty_pkey");

            entity.HasAlternateKey(e => new { e.PenaltyId, e.BehaviorId })
                .HasName("uq_penalty_id_behavior");

            entity.ToTable("penalty");

            entity.HasIndex(e => e.BehaviorId, "ux_penalty_one_active_per_behavior")
                .IsUnique()
                .HasFilter("is_active = true");

            entity.Property(e => e.PenaltyId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("penalty_id");
            entity.Property(e => e.BehaviorId).HasColumnName("behavior_id");
            entity.Property(e => e.CreatedByStaffId).HasColumnName("created_by_staff_id");
            entity.Property(e => e.CredibilityDeduction).HasColumnName("credibility_deduction");
            entity.Property(e => e.SupportPointDeduction)
                .HasDefaultValue(0)
                .HasColumnName("support_point_deduction");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.PenaltyName)
                .HasMaxLength(150)
                .HasColumnName("penalty_name");
            entity.Property(e => e.SuspensionMinutes).HasColumnName("suspension_minutes");
            entity.Property(e => e.IsPermanentSuspension)
                .HasDefaultValue(false)
                .HasColumnName("is_permanent_suspension");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Behavior).WithMany(p => p.Penalties)
                .HasForeignKey(d => d.BehaviorId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_penalty_behavior");

            entity.HasOne(d => d.CreatedByStaff).WithMany(p => p.Penalties)
                .HasForeignKey(d => d.CreatedByStaffId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_penalty_creator");
        });

        modelBuilder.Entity<PointRestoreRequest>(entity =>
        {
            entity.HasKey(e => e.RestoreRequestId).HasName("point_restore_request_pkey");

            entity.ToTable("point_restore_request");

            entity.HasIndex(e => new { e.Status, e.CreatedAt }, "ix_restore_request_status");

            entity.Property(e => e.RestoreRequestId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("restore_request_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.CredibilityHistoryId).HasColumnName("credibility_history_id");
            entity.Property(e => e.RequestContent).HasColumnName("request_content");
            entity.Property(e => e.RequesterUserId).HasColumnName("requester_user_id");
            entity.Property(e => e.RestoredPoints).HasColumnName("restored_points");
            entity.Property(e => e.ReviewNote).HasColumnName("review_note");
            entity.Property(e => e.ReviewedAt).HasColumnName("reviewed_at");
            entity.Property(e => e.ReviewedByStaffId).HasColumnName("reviewed_by_staff_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.SupportPointHistoryId).HasColumnName("support_point_history_id");

            entity.HasOne(d => d.CredibilityHistory).WithMany(p => p.PointRestoreRequests)
                .HasForeignKey(d => d.CredibilityHistoryId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_restore_cred_history");

            entity.HasOne(d => d.RequesterUser).WithMany(p => p.PointRestoreRequests)
                .HasForeignKey(d => d.RequesterUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_restore_requester");

            entity.HasOne(d => d.ReviewedByStaff).WithMany(p => p.PointRestoreRequests)
                .HasForeignKey(d => d.ReviewedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_restore_reviewer");

            entity.HasOne(d => d.SupportPointHistory).WithMany(p => p.PointRestoreRequests)
                .HasForeignKey(d => d.SupportPointHistoryId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_restore_support_history");
        });

        modelBuilder.Entity<Report>(entity =>
        {
            entity.HasKey(e => e.ReportId).HasName("report_pkey");

            entity.ToTable("report");

            entity.HasIndex(e => new { e.Status, e.CreatedAt }, "ix_report_status");

            entity.HasIndex(e => new { e.CommentId, e.Status, e.ReporterUserId }, "ix_report_comment_status")
                .HasFilter("comment_id IS NOT NULL");

            entity.Property(e => e.ReportId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("report_id");
            entity.Property(e => e.CheckpointId).HasColumnName("checkpoint_id");
            entity.Property(e => e.CommentId).HasColumnName("comment_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.Reason).HasColumnName("reason");
            entity.Property(e => e.ReportedAppUserId).HasColumnName("reported_app_user_id");
            entity.Property(e => e.ReportedStaffId).HasColumnName("reported_staff_id");
            entity.Property(e => e.ReporterUserId).HasColumnName("reporter_user_id");
            entity.Property(e => e.ReviewNote).HasColumnName("review_note");
            entity.Property(e => e.ReviewedAt).HasColumnName("reviewed_at");
            entity.Property(e => e.ReviewedByStaffId).HasColumnName("reviewed_by_staff_id");
            entity.Property(e => e.RouteId).HasColumnName("route_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.ZoneId).HasColumnName("zone_id");

            entity.HasOne(d => d.Checkpoint).WithMany(p => p.Reports)
                .HasForeignKey(d => d.CheckpointId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_report_checkpoint");

            entity.HasOne(d => d.Comment).WithMany(p => p.Reports)
                .HasForeignKey(d => d.CommentId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_report_comment");

            entity.HasOne(d => d.ReportedAppUser).WithMany(p => p.ReportReportedAppUsers)
                .HasForeignKey(d => d.ReportedAppUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_reported_user");

            entity.HasOne(d => d.ReportedStaff).WithMany(p => p.ReportReportedStaffs)
                .HasForeignKey(d => d.ReportedStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_reported_staff");

            entity.HasOne(d => d.ReporterUser).WithMany(p => p.ReportReporterUsers)
                .HasForeignKey(d => d.ReporterUserId)
                .HasConstraintName("fk_reporter");

            entity.HasOne(d => d.ReviewedByStaff).WithMany(p => p.ReportReviewedByStaffs)
                .HasForeignKey(d => d.ReviewedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_report_reviewer");

            entity.HasOne(d => d.Route).WithMany(p => p.Reports)
                .HasForeignKey(d => d.RouteId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_report_route");

            entity.HasOne(d => d.Zone).WithMany(p => p.Reports)
                .HasForeignKey(d => d.ZoneId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_report_zone");
        });

        modelBuilder.Entity<AdditionalRescueRequest>(entity =>
        {
            entity.HasKey(e => e.AdditionalRescueRequestId)
                .HasName("additional_rescue_request_pkey");
            entity.ToTable("additional_rescue_request", table =>
            {
                table.HasCheckConstraint(
                    "ck_additional_rescue_requested_count",
                    "requested_supporter_count BETWEEN 1 AND 2");
                table.HasCheckConstraint(
                    "ck_additional_rescue_accepted_count",
                    "accepted_supporter_count BETWEEN 0 AND requested_supporter_count");
                table.HasCheckConstraint(
                    "ck_additional_rescue_status",
                    "status IN ('active', 'fulfilled', 'expired', 'cancelled')");
            });
            entity.HasIndex(e => e.SosRequestId, "ix_additional_rescue_sos");
            entity.HasIndex(e => e.RequestingRescueRequestId, "ux_additional_rescue_active_request")
                .IsUnique()
                .HasFilter("status = 'active'");
            entity.Property(e => e.AdditionalRescueRequestId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("additional_rescue_request_id");
            entity.Property(e => e.SosRequestId).HasColumnName("sos_request_id");
            entity.Property(e => e.RequestingRescueRequestId)
                .HasColumnName("requesting_rescue_request_id");
            entity.Property(e => e.RequestingSupporterUserId)
                .HasColumnName("requesting_supporter_user_id");
            entity.Property(e => e.Reason).HasMaxLength(500).HasColumnName("reason");
            entity.Property(e => e.RequestedSupporterCount)
                .HasColumnName("requested_supporter_count");
            entity.Property(e => e.AcceptedSupporterCount)
                .HasDefaultValue(0)
                .HasColumnName("accepted_supporter_count");
            entity.Property(e => e.Status).HasMaxLength(20).HasColumnName("status");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.FulfilledAt).HasColumnName("fulfilled_at");

            entity.HasOne(e => e.SosRequest).WithMany(e => e.AdditionalRescueRequests)
                .HasForeignKey(e => e.SosRequestId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_additional_rescue_sos");
            entity.HasOne(e => e.RequestingRescueRequest).WithMany()
                .HasForeignKey(e => e.RequestingRescueRequestId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_additional_rescue_requesting_rescue");
            entity.HasOne(e => e.RequestingSupporterUser).WithMany(e => e.AdditionalRescueRequests)
                .HasForeignKey(e => e.RequestingSupporterUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_additional_rescue_requesting_supporter");
        });

        modelBuilder.Entity<SupporterPresence>(entity =>
        {
            entity.HasKey(e => e.PresenceId).HasName("supporter_presence_pkey");
            entity.ToTable("supporter_presence");
            entity.HasIndex(e => e.ConnectionId, "ux_supporter_presence_connection").IsUnique();
            entity.HasIndex(e => new { e.SupporterUserId, e.LastHeartbeatAt }, "ix_supporter_presence_online")
                .IsDescending(false, true)
                .HasFilter("disconnected_at IS NULL");
            entity.Property(e => e.PresenceId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("presence_id");
            entity.Property(e => e.SupporterUserId).HasColumnName("supporter_user_id");
            entity.Property(e => e.ConnectionId).HasMaxLength(200).HasColumnName("connection_id");
            entity.Property(e => e.ConnectedAt).HasColumnName("connected_at");
            entity.Property(e => e.LastHeartbeatAt).HasColumnName("last_heartbeat_at");
            entity.Property(e => e.DisconnectedAt).HasColumnName("disconnected_at");
            entity.HasOne(e => e.SupporterUser).WithMany(e => e.SupporterPresences)
                .HasForeignKey(e => e.SupporterUserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_supporter_presence_user");
        });

        modelBuilder.Entity<RescueRequest>(entity =>
        {
            entity.HasKey(e => e.RescueRequestId).HasName("rescue_request_pkey");

            entity.ToTable("rescue_request");

            entity.HasIndex(e => new { e.SosRequestId, e.Status }, "ix_rescue_sos_status");

            entity.HasIndex(e => new { e.SupporterUserId, e.Status }, "ix_rescue_supporter_status");

            entity.HasIndex(e => new { e.SupporterUserId, e.AssignedAt }, "ix_rescue_supporter_assigned_at")
                .IsDescending(false, true);

            entity.HasIndex(e => new { e.CompletionSubmittedAt, e.RescueRequestId }, "ix_rescue_pending_review_submitted")
                .HasFilter("((reward_review_status)::text = 'pending'::text)");

            entity.HasIndex(e => new { e.SosRequestId, e.SupporterUserId }, "ux_open_rescue_assignment")
                .IsUnique()
                .HasFilter("((status)::text = ANY ((ARRAY['pending'::character varying, 'accepted'::character varying, 'en_route'::character varying, 'arrived'::character varying, 'reserved'::character varying, 'pending_review'::character varying])::text[]))");

            entity.HasIndex(e => e.SosRequestId, "ux_active_primary_rescue_per_sos")
                .IsUnique()
                .HasFilter("additional_rescue_request_id IS NULL AND ((status)::text = ANY ((ARRAY['pending'::character varying, 'accepted'::character varying, 'en_route'::character varying, 'arrived'::character varying, 'reserved'::character varying, 'pending_review'::character varying])::text[]))");

            entity.HasIndex(e => e.SupporterUserId, "ux_active_rescue_per_supporter")
                .IsUnique()
                .HasFilter("((status)::text = ANY ((ARRAY['pending'::character varying, 'accepted'::character varying, 'en_route'::character varying, 'arrived'::character varying, 'reserved'::character varying])::text[]))");

            entity.Property(e => e.RescueRequestId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("rescue_request_id");
            entity.Property(e => e.AssignedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("assigned_at");
            entity.Property(e => e.CancelReason).HasColumnName("cancel_reason");
            entity.Property(e => e.CancelledAt).HasColumnName("cancelled_at");
            entity.Property(e => e.CompletionImageUrl)
                .HasMaxLength(2048)
                .HasColumnName("completion_image_url");
            entity.Property(e => e.CompletionSubmittedAt).HasColumnName("completion_submitted_at");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.DispatcherStaffId).HasColumnName("dispatcher_staff_id");
            entity.Property(e => e.AdditionalRescueRequestId).HasColumnName("additional_rescue_request_id");
            entity.Property(e => e.RespondedAt).HasColumnName("responded_at");
            entity.Property(e => e.RewardReviewStatus)
                .HasMaxLength(20)
                .HasColumnName("reward_review_status");
            entity.Property(e => e.ReviewedAt).HasColumnName("reviewed_at");
            entity.Property(e => e.ReviewNote).HasColumnName("review_note");
            entity.Property(e => e.SosRequestId).HasColumnName("sos_request_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.SupporterUserId).HasColumnName("supporter_user_id");

            entity.HasOne(d => d.DispatcherStaff).WithMany(p => p.RescueRequests)
                .HasForeignKey(d => d.DispatcherStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_rescue_dispatcher");

            entity.HasOne(d => d.AdditionalRescueRequest)
                .WithMany(p => p.AcceptedRescueRequests)
                .HasForeignKey(d => d.AdditionalRescueRequestId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_rescue_additional_request");

            entity.HasOne(d => d.SosRequest).WithMany(p => p.RescueRequests)
                .HasForeignKey(d => d.SosRequestId)
                .HasConstraintName("fk_rescue_sos");

            entity.HasOne(d => d.SupporterUser).WithMany(p => p.RescueRequests)
                .HasForeignKey(d => d.SupporterUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_rescue_supporter");
        });

        modelBuilder.Entity<SafetyCircle>(entity =>
        {
            entity.HasKey(e => e.CircleId).HasName("safety_circle_pkey");

            entity.ToTable("safety_circle");

            entity.HasIndex(e => e.OwnerUserId, "ix_circle_owner");

            entity.Property(e => e.CircleId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("circle_id");
            entity.Property(e => e.CircleName)
                .HasMaxLength(150)
                .HasColumnName("circle_name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.OwnerUser).WithMany(p => p.SafetyCircles)
                .HasForeignKey(d => d.OwnerUserId)
                .HasConstraintName("fk_circle_owner");
        });

        modelBuilder.Entity<SosCompletionConfirmation>(entity =>
        {
            entity.HasKey(e => e.ConfirmationId).HasName("sos_completion_confirmation_pkey");
            entity.ToTable("sos_completion_confirmation");
            entity.HasIndex(e => new { e.SosRequestId, e.AttemptNumber }, "ux_sos_completion_attempt")
                .IsUnique();
            entity.HasIndex(e => e.SosRequestId, "ux_sos_completion_pending")
                .IsUnique()
                .HasFilter("status = 'pending'");
            entity.HasIndex(e => new { e.Status, e.ExpiresAt }, "ix_sos_completion_expiry")
                .HasFilter("status = 'pending'");
            entity.Property(e => e.ConfirmationId).HasColumnName("confirmation_id");
            entity.Property(e => e.SosRequestId).HasColumnName("sos_request_id");
            entity.Property(e => e.InitiatedByRescueRequestId).HasColumnName("initiated_by_rescue_request_id");
            entity.Property(e => e.AttemptNumber).HasColumnName("attempt_number");
            entity.Property(e => e.Status).HasMaxLength(30).HasColumnName("status");
            entity.Property(e => e.StartedAt).HasColumnName("started_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.RespondedAt).HasColumnName("responded_at");
            entity.Property(e => e.ContinueReason).HasMaxLength(100).HasColumnName("continue_reason");
            entity.Property(e => e.ContinueDescription).HasMaxLength(1000).HasColumnName("continue_description");
            entity.Property(e => e.ContinueEvidenceUrl).HasMaxLength(2048).HasColumnName("continue_evidence_url");
            entity.HasOne(e => e.SosRequest).WithMany(e => e.CompletionConfirmations)
                .HasForeignKey(e => e.SosRequestId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_sos_completion_sos");
            entity.HasOne(e => e.InitiatedByRescueRequest).WithMany(e => e.InitiatedCompletionConfirmations)
                .HasForeignKey(e => e.InitiatedByRescueRequestId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_sos_completion_rescue");
        });

        modelBuilder.Entity<SafetyCircleMember>(entity =>
        {
            entity.HasKey(e => e.CircleMemberId).HasName("safety_circle_member_pkey");

            entity.ToTable("safety_circle_member");

            entity.HasIndex(e => new { e.MemberUserId, e.Status }, "ix_circle_member_user_status");

            entity.HasIndex(e => new { e.CircleId, e.MemberUserId }, "safety_circle_member_circle_id_member_user_id_key").IsUnique();

            entity.Property(e => e.CircleMemberId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("circle_member_id");
            entity.Property(e => e.CircleId).HasColumnName("circle_id");
            entity.Property(e => e.EvocativeName)
                .HasMaxLength(150)
                .HasColumnName("evocative_name");
            entity.Property(e => e.InvitedAt).HasColumnName("invited_at");
            entity.Property(e => e.JoinedAt).HasColumnName("joined_at");
            entity.Property(e => e.LocationSharingConsent).HasColumnName("location_sharing_consent");
            entity.Property(e => e.MemberUserId).HasColumnName("member_user_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasColumnName("status");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Circle).WithMany(p => p.SafetyCircleMembers)
                .HasForeignKey(d => d.CircleId)
                .HasConstraintName("fk_circle_member_circle");

            entity.HasOne(d => d.MemberUser).WithMany(p => p.SafetyCircleMembers)
                .HasForeignKey(d => d.MemberUserId)
                .HasConstraintName("fk_circle_member_user");
        });

        modelBuilder.Entity<SosExtensionDevice>(entity =>
        {
            entity.HasKey(e => e.ExtensionDeviceId).HasName("sos_extension_device_pkey");

            entity.ToTable("sos_extension_device");

            entity.HasIndex(e => e.DeviceSerial, "sos_extension_device_device_serial_key").IsUnique();

            entity.Property(e => e.ExtensionDeviceId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("extension_device_id");
            entity.Property(e => e.DeviceName)
                .HasMaxLength(150)
                .HasColumnName("device_name");
            entity.Property(e => e.DeviceSerial)
                .HasMaxLength(100)
                .HasColumnName("device_serial");
            entity.Property(e => e.LastConnectedAt).HasColumnName("last_connected_at");
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.PairedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("paired_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasColumnName("status");

            entity.HasOne(d => d.OwnerUser).WithMany(p => p.SosExtensionDevices)
                .HasForeignKey(d => d.OwnerUserId)
                .HasConstraintName("fk_extension_owner");
        });

        modelBuilder.Entity<SosRequest>(entity =>
        {
            entity.HasKey(e => e.SosRequestId).HasName("sos_request_pkey");

            entity.ToTable("sos_request");

            entity.HasIndex(e => new { e.Status, e.TriggeredAt }, "ix_sos_active").HasFilter("((status)::text = ANY ((ARRAY['pending'::character varying, 'active'::character varying])::text[]))");

            entity.HasIndex(e => e.LastLocation, "ix_sos_last_location").HasMethod("gist");

            entity.HasIndex(e => e.Location, "ix_sos_location").HasMethod("gist");

            entity.HasIndex(e => new { e.RequesterUserId, e.Status }, "ix_sos_requester_status");

            entity.Property(e => e.SosRequestId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("sos_request_id");
            entity.Property(e => e.ClosedAt).HasColumnName("closed_at");
            entity.Property(e => e.CloseReasonCode)
                .HasMaxLength(30)
                .HasColumnName("close_reason_code");
            entity.Property(e => e.CloseReasonDetail).HasColumnName("close_reason_detail");
            entity.Property(e => e.DangerLevel)
                .HasMaxLength(30)
                .HasColumnName("danger_level");
            entity.Property(e => e.ExtensionDeviceId).HasColumnName("extension_device_id");
            entity.Property(e => e.LastLocation)
                .HasColumnType("geometry(Point,4326)")
                .HasColumnName("last_location");
            entity.Property(e => e.LastLocationCapturedAt).HasColumnName("last_location_captured_at");
            entity.Property(e => e.Location)
                .HasColumnType("geometry(Point,4326)")
                .HasColumnName("location");
            entity.Property(e => e.LocationAccuracyM)
                .HasPrecision(10, 2)
                .HasColumnName("location_accuracy_m");
            entity.Property(e => e.LocationCapturedAt).HasColumnName("location_captured_at");
            entity.Property(e => e.MessageSnapshot).HasColumnName("message_snapshot");
            entity.Property(e => e.RequesterUserId).HasColumnName("requester_user_id");
            entity.Property(e => e.SettingsSnapshot)
                .HasColumnType("jsonb")
                .HasColumnName("settings_snapshot");
            entity.Property(e => e.ShortcutId).HasColumnName("shortcut_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.TriggeredAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("triggered_at");

            entity.HasOne(d => d.ExtensionDevice).WithMany(p => p.SosRequests)
                .HasForeignKey(d => d.ExtensionDeviceId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_sos_extension");

            entity.HasOne(d => d.RequesterUser).WithMany(p => p.SosRequests)
                .HasForeignKey(d => d.RequesterUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_sos_requester");

            entity.HasOne(d => d.Shortcut).WithMany(p => p.SosRequests)
                .HasForeignKey(d => d.ShortcutId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_sos_shortcut");
        });

        modelBuilder.Entity<SosShortcut>(entity =>
        {
            entity.HasKey(e => e.ShortcutId).HasName("sos_shortcut_pkey");

            entity.ToTable("sos_shortcut");

            entity.HasIndex(e => e.UserId, "ix_shortcut_user_enabled").HasFilter("is_enabled");

            entity.Property(e => e.ShortcutId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("shortcut_id");
            entity.Property(e => e.AutoRecordEvidence).HasColumnName("auto_record_evidence");
            entity.Property(e => e.ContentTemplate).HasColumnName("content_template");
            entity.Property(e => e.CountdownSeconds).HasColumnName("countdown_seconds");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(true)
                .HasColumnName("is_enabled");
            entity.Property(e => e.NotifyContacts).HasColumnName("notify_contacts");
            entity.Property(e => e.NotifySafetyCircle).HasColumnName("notify_safety_circle");
            entity.Property(e => e.UseContactSettings).HasColumnName("use_contact_settings");
            entity.Property(e => e.ShortcutName)
                .HasMaxLength(150)
                .HasColumnName("shortcut_name");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.SosShortcuts)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("fk_shortcut_user");
        });

        modelBuilder.Entity<Staff>(entity =>
        {
            entity.HasKey(e => e.StaffId).HasName("staff_pkey");

            entity.ToTable("staff");

            entity.HasIndex(e => e.Email, "staff_email_key").IsUnique();

            entity.HasIndex(e => e.GoogleSub, "staff_google_sub_key").IsUnique();

            entity.HasIndex(e => e.PhoneNumber, "staff_phone_number_key").IsUnique();

            entity.HasIndex(e => e.StaffCode, "staff_staff_code_key").IsUnique();

            entity.Property(e => e.StaffId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("staff_id");
            entity.Property(e => e.AssignedArea).HasColumnName("assigned_area");
            entity.Property(e => e.AvatarUrl)
                .HasMaxLength(2048)
                .HasColumnName("avatar_url");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedByStaffId).HasColumnName("created_by_staff_id");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.EmailVerifiedAt).HasColumnName("email_verified_at");
            entity.Property(e => e.FullName)
                .HasMaxLength(150)
                .HasColumnName("full_name");
            entity.Property(e => e.GoogleSub)
                .HasMaxLength(255)
                .HasColumnName("google_sub");
            entity.Property(e => e.MustChangePassword)
                .HasDefaultValue(true)
                .HasColumnName("must_change_password");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(60)
                .HasColumnName("password_hash");
            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(20)
                .HasColumnName("phone_number");
            entity.Property(e => e.Position)
                .HasMaxLength(25)
                .HasColumnName("position");
            entity.Property(e => e.StaffCode)
                .HasMaxLength(100)
                .HasColumnName("staff_code");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'pending'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.CreatedByStaff).WithMany(p => p.InverseCreatedByStaff)
                .HasForeignKey(d => d.CreatedByStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_staff_created_by");
        });

        modelBuilder.Entity<SupportPointHistory>(entity =>
        {
            entity.HasKey(e => e.SupportPointHistoryId).HasName("support_point_history_pkey");

            entity.ToTable("support_point_history");

            entity.HasIndex(e => new { e.SupporterUserId, e.CreatedAt }, "ix_support_history_user_created").IsDescending(false, true);

            entity.HasIndex(e => e.RescueRequestId, "ix_support_history_rescue");

            entity.HasIndex(e => e.SourceRestoreRequestId, "ix_support_history_restore");

            entity.HasIndex(e => e.ViolationRecordId, "ix_support_history_violation");

            entity.HasIndex(e => e.IdempotencyKey, "support_point_history_idempotency_key_key").IsUnique();

            entity.HasIndex(e => e.SourceRestoreRequestId, "ux_support_history_one_restore").IsUnique();

            entity.HasIndex(e => e.ViolationRecordId, "ux_support_history_one_violation").IsUnique();

            entity.HasIndex(e => new { e.RescueRequestId, e.EventType }, "ux_support_history_rescue_event")
                .IsUnique()
                .HasFilter($"event_type = '{SupportPointEventTypes.RescueReward}'");

            entity.Property(e => e.SupportPointHistoryId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("support_point_history_id");
            entity.Property(e => e.PerformedByStaffId).HasColumnName("performed_by_staff_id");
            entity.Property(e => e.BalanceAfter).HasColumnName("balance_after");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.EventType)
                .HasMaxLength(30)
                .HasColumnName("event_type");
            entity.Property(e => e.IdempotencyKey)
                .HasMaxLength(200)
                .HasColumnName("idempotency_key");
            entity.Property(e => e.PointDelta).HasColumnName("point_delta");
            entity.Property(e => e.Reason).HasColumnName("reason");
            entity.Property(e => e.RescueRequestId).HasColumnName("rescue_request_id");
            entity.Property(e => e.SourceRestoreRequestId).HasColumnName("source_restore_request_id");
            entity.Property(e => e.SupporterUserId).HasColumnName("supporter_user_id");
            entity.Property(e => e.ViolationRecordId).HasColumnName("violation_record_id");

            entity.HasOne(d => d.PerformedByStaff).WithMany(p => p.SupportPointHistories)
                .HasForeignKey(d => d.PerformedByStaffId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_support_history_performer");

            entity.HasOne(d => d.RescueRequest).WithMany(p => p.SupportPointHistories)
                .HasForeignKey(d => d.RescueRequestId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_support_history_rescue");

            entity.HasOne(d => d.SourceRestoreRequest).WithMany(p => p.RestorationHistories)
                .HasForeignKey(d => d.SourceRestoreRequestId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_support_history_restore_request");

            entity.HasOne(d => d.SupporterUser).WithMany(p => p.SupportPointHistories)
                .HasForeignKey(d => d.SupporterUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_support_history_supporter");

            entity.HasOne(d => d.ViolationRecord).WithMany(p => p.SupportPointHistories)
                .HasForeignKey(d => d.ViolationRecordId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_support_history_violation");
        });

        modelBuilder.Entity<SupporterPerformance>(entity =>
        {
            entity.HasKey(e => e.SupporterUserId).HasName("supporter_performance_pkey");

            entity.ToTable("supporter_performance");

            entity.Property(e => e.SupporterUserId)
                .ValueGeneratedNever()
                .HasColumnName("supporter_user_id");
            entity.Property(e => e.AverageResponseSeconds)
                .HasPrecision(12, 2)
                .HasColumnName("average_response_seconds");
            entity.Property(e => e.CancelledRescues).HasColumnName("cancelled_rescues");
            entity.Property(e => e.CompletedRescues).HasColumnName("completed_rescues");
            entity.Property(e => e.CurrentSupportPoints).HasColumnName("current_support_points");
            entity.Property(e => e.LifecycleData)
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'{\"version\":1,\"events\":[],\"summary\":{}}'::jsonb")
                .HasColumnName("lifecycle_data");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.SupporterUser).WithOne(p => p.SupporterPerformance)
                .HasForeignKey<SupporterPerformance>(d => d.SupporterUserId)
                .HasConstraintName("fk_performance_supporter");
        });

        modelBuilder.Entity<SystemActivityLog>(entity =>
        {
            entity.HasKey(e => e.ActivityLogId).HasName("system_activity_log_pkey");

            entity.ToTable("system_activity_log");

            entity.HasIndex(e => e.CreatedAt, "ix_activity_created_at").IsDescending();

            entity.HasIndex(e => new { e.EntityType, e.EntityId, e.CreatedAt }, "ix_activity_entity").IsDescending(false, false, true);

            entity.Property(e => e.ActivityLogId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("activity_log_id");
            entity.Property(e => e.ActionCode)
                .HasMaxLength(100)
                .HasColumnName("action_code");
            entity.Property(e => e.ActorAppUserId).HasColumnName("actor_app_user_id");
            entity.Property(e => e.ActorStaffId).HasColumnName("actor_staff_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.EntityId).HasColumnName("entity_id");
            entity.Property(e => e.EntityType)
                .HasMaxLength(30)
                .HasColumnName("entity_type");
            entity.Property(e => e.IpAddress).HasColumnName("ip_address");
            entity.Property(e => e.Metadata)
                .HasColumnType("jsonb")
                .HasColumnName("metadata");
            entity.Property(e => e.RequestId).HasColumnName("request_id");
            entity.Property(e => e.Result)
                .HasMaxLength(20)
                .HasColumnName("result");

            entity.HasOne(d => d.ActorAppUser).WithMany(p => p.SystemActivityLogs)
                .HasForeignKey(d => d.ActorAppUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_activity_app_actor");

            entity.HasOne(d => d.ActorStaff).WithMany(p => p.SystemActivityLogs)
                .HasForeignKey(d => d.ActorStaffId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_activity_staff_actor");
        });

        modelBuilder.Entity<ViolationBehavior>(entity =>
        {
            entity.HasKey(e => e.BehaviorId).HasName("violation_behavior_pkey");

            entity.ToTable("violation_behavior");

            entity.HasIndex(e => e.BehaviorCode, "violation_behavior_behavior_code_key").IsUnique();

            entity.Property(e => e.BehaviorId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("behavior_id");
            entity.Property(e => e.BehaviorCode)
                .HasMaxLength(100)
                .HasColumnName("behavior_code");
            entity.Property(e => e.BehaviorName)
                .HasMaxLength(150)
                .HasColumnName("behavior_name");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.Severity)
                .HasMaxLength(20)
                .HasColumnName("severity");
            entity.Property(e => e.TargetActorType)
                .HasMaxLength(20)
                .HasDefaultValueSql("'GENERAL'::character varying")
                .HasColumnName("target_actor_type");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("updated_at");
        });

        modelBuilder.Entity<ViolationRecord>(entity =>
        {
            entity.HasKey(e => e.ViolationRecordId).HasName("violation_record_pkey");

            entity.ToTable("violation_record");

            entity.HasIndex(e => new { e.UserId, e.Status }, "ix_violation_user_status");

            entity.Property(e => e.ViolationRecordId)
                .HasDefaultValueSql("uuidv7()")
                .HasColumnName("violation_record_id");
            entity.Property(e => e.AppliedCredibilityDeduction).HasColumnName("applied_credibility_deduction");
            entity.Property(e => e.AppliedSupportPointDeduction)
                .HasDefaultValue(0)
                .HasColumnName("applied_support_point_deduction");
            entity.Property(e => e.AppliedSuspensionMinutes).HasColumnName("applied_suspension_minutes");
            entity.Property(e => e.AppliedPermanentSuspension)
                .HasDefaultValue(false)
                .HasColumnName("applied_permanent_suspension");
            entity.Property(e => e.BehaviorId).HasColumnName("behavior_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("clock_timestamp()")
                .HasColumnName("created_at");
            entity.Property(e => e.HandledByStaffId).IsRequired(false).HasColumnName("handled_by_staff_id");
            entity.Property(e => e.PenaltyId).HasColumnName("penalty_id");
            entity.Property(e => e.Reason).HasColumnName("reason");
            entity.Property(e => e.ResolvedAt).HasColumnName("resolved_at");
            entity.Property(e => e.SourceReportId).HasColumnName("source_report_id");
            entity.Property(e => e.SupporterSuspensionUntil).HasColumnName("supporter_suspension_until");
            entity.Property(e => e.AppealDeadline).HasColumnName("appeal_deadline");
            entity.Property(e => e.AccountSuspensionFrom).HasColumnName("account_suspension_from");
            entity.Property(e => e.AppealReason).HasColumnName("appeal_reason");
            entity.Property(e => e.AppealSubmittedAt).HasColumnName("appeal_submitted_at");
            entity.Property(e => e.AppealDecision).HasColumnName("appeal_decision");
            entity.Property(e => e.AppealReviewNote).HasColumnName("appeal_review_note");
            entity.Property(e => e.AppealReviewedAt).HasColumnName("appeal_reviewed_at");
            entity.Property(e => e.AppealReviewedByStaffId).HasColumnName("appeal_reviewed_by_staff_id");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValueSql("'valid'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.Behavior).WithMany(p => p.ViolationRecords)
                .HasForeignKey(d => d.BehaviorId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_violation_behavior");

            entity.HasOne(d => d.HandledByStaff).WithMany(p => p.ViolationRecords)
                .HasForeignKey(d => d.HandledByStaffId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_violation_handler");

            entity.HasOne(d => d.Penalty).WithMany(p => p.ViolationRecords)
                .HasForeignKey(d => new { d.PenaltyId, d.BehaviorId })
                .HasPrincipalKey(p => new { p.PenaltyId, p.BehaviorId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_violation_penalty_behavior");

            entity.HasOne(d => d.SourceReport).WithMany(p => p.ViolationRecords)
                .HasForeignKey(d => d.SourceReportId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_violation_report");

            entity.HasOne(d => d.User).WithMany(p => p.ViolationRecords)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_violation_user");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
