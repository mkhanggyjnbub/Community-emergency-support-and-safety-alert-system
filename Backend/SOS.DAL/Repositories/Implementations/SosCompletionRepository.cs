using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class SosCompletionRepository(SosDbContext dbContext) : ISosCompletionRepository
{
    private static readonly string[] ActiveRescueStatuses =
        ["accepted", "en_route", "arrived"];

    public async Task<SosCompletionStartResult> StartAsync(
        Guid rescueRequestId,
        Guid supporterUserId,
        string completionImageUrl,
        DateTime startedAt,
        DateTime expiresAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM rescue_request WHERE rescue_request_id = {rescueRequestId} FOR UPDATE",
                cancellationToken);
            var rescue = await dbContext.RescueRequests
                .Include(item => item.SosRequest)
                .SingleOrDefaultAsync(item => item.RescueRequestId == rescueRequestId, cancellationToken)
                ?? throw new KeyNotFoundException("Rescue request not found.");
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM sos_request WHERE sos_request_id = {rescue.SosRequestId} FOR UPDATE",
                cancellationToken);

            if (rescue.SupporterUserId != supporterUserId)
                throw new UnauthorizedAccessException("This rescue is assigned to another Supporter.");
            if (rescue.AdditionalRescueRequestId is not null)
                throw new InvalidOperationException("Only the primary Supporter can complete the SOS request.");
            if (!ActiveRescueStatuses.Contains(rescue.Status))
                throw new InvalidOperationException("Only an active rescue can be submitted for confirmation.");
            if (rescue.SosRequest.Status != "active")
                throw new InvalidOperationException("The SOS request is not in progress.");

            var activeAssignments = await dbContext.RescueRequests
                .Where(item => item.SosRequestId == rescue.SosRequestId &&
                    ActiveRescueStatuses.Contains(item.Status))
                .ToListAsync(cancellationToken);
            if (activeAssignments.Count == 0)
                throw new InvalidOperationException("The SOS request has no active Supporter.");

            var attempt = await dbContext.SosCompletionConfirmations
                .Where(item => item.SosRequestId == rescue.SosRequestId)
                .MaxAsync(item => (int?)item.AttemptNumber, cancellationToken) ?? 0;
            var confirmation = new SosCompletionConfirmation
            {
                ConfirmationId = Guid.CreateVersion7(),
                SosRequestId = rescue.SosRequestId,
                InitiatedByRescueRequestId = rescue.RescueRequestId,
                AttemptNumber = attempt + 1,
                Status = "pending",
                StartedAt = startedAt,
                ExpiresAt = expiresAt
            };
            rescue.CompletionImageUrl = completionImageUrl;
            rescue.CompletionSubmittedAt = startedAt;
            foreach (var assignment in activeAssignments) assignment.Status = "reserved";
            rescue.SosRequest.Status = "pending_confirmation";
            await dbContext.SosCompletionConfirmations.AddAsync(confirmation, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new SosCompletionStartResult(
                confirmation,
                rescue.SosRequest.RequesterUserId,
                activeAssignments.Select(item => item.SupporterUserId).Distinct().ToArray());
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<SosCompletionDecisionResult> DecideAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        bool needsMoreSupport,
        string? reason,
        string? description,
        string? evidenceUrl,
        DateTime decidedAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM sos_request WHERE sos_request_id = {sosRequestId} FOR UPDATE",
                cancellationToken);
            var sos = await dbContext.SosRequests.SingleOrDefaultAsync(
                item => item.SosRequestId == sosRequestId, cancellationToken)
                ?? throw new KeyNotFoundException("SOS request not found.");
            if (sos.RequesterUserId != requesterUserId)
                throw new UnauthorizedAccessException("Only the Customer who created the SOS can respond.");

            var confirmation = await dbContext.SosCompletionConfirmations
                .FromSqlInterpolated($"SELECT * FROM sos_completion_confirmation WHERE sos_request_id = {sosRequestId} AND status = 'pending' ORDER BY started_at DESC LIMIT 1 FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("There is no pending completion confirmation.");
            var assignments = await dbContext.RescueRequests
                .Where(item => item.SosRequestId == sosRequestId && item.Status == "reserved")
                .ToListAsync(cancellationToken);
            var autoClosed = decidedAt >= confirmation.ExpiresAt;
            IReadOnlyList<Guid> demotedSupporterUserIds = [];
            if (autoClosed || !needsMoreSupport)
            {
                Complete(sos, confirmation, assignments, decidedAt,
                    autoClosed ? "auto_closed" : "customer_confirmed");
                demotedSupporterUserIds = await FinalizePendingDemotionsAsync(
                    assignments, decidedAt, cancellationToken);
            }
            else
            {
                confirmation.Status = "continued";
                confirmation.RespondedAt = decidedAt;
                confirmation.ContinueReason = reason;
                confirmation.ContinueDescription = description;
                confirmation.ContinueEvidenceUrl = evidenceUrl;
                sos.Status = "active";
                foreach (var assignment in assignments) assignment.Status = "arrived";
            }
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new SosCompletionDecisionResult(
                confirmation,
                sos.RequesterUserId,
                assignments.Select(item => item.SupporterUserId).Distinct().ToArray(),
                autoClosed || !needsMoreSupport,
                autoClosed,
                demotedSupporterUserIds);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<SosCompletionDecisionResult>> CloseExpiredAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        var results = new List<SosCompletionDecisionResult>();
        for (var index = 0; index < batchSize; index++)
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var confirmationId = await dbContext.SosCompletionConfirmations
                .AsNoTracking()
                .Where(item => item.Status == "pending" && item.ExpiresAt <= utcNow)
                .OrderBy(item => item.ExpiresAt)
                .Select(item => (Guid?)item.ConfirmationId)
                .FirstOrDefaultAsync(cancellationToken);
            if (confirmationId is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                break;
            }
            var sosRequestId = await dbContext.SosCompletionConfirmations
                .AsNoTracking()
                .Where(item => item.ConfirmationId == confirmationId.Value)
                .Select(item => item.SosRequestId)
                .SingleAsync(cancellationToken);
            // Customer decisions and expiry processing always lock the SOS row
            // before the confirmation row. This ordering avoids a deadline race
            // becoming a database deadlock.
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM sos_request WHERE sos_request_id = {sosRequestId} FOR UPDATE",
                cancellationToken);
            var confirmation = await dbContext.SosCompletionConfirmations
                .FromSqlInterpolated($"SELECT * FROM sos_completion_confirmation WHERE confirmation_id = {confirmationId.Value} AND status = 'pending' AND expires_at <= {utcNow} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken);
            if (confirmation is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                continue;
            }
            var sos = await dbContext.SosRequests.SingleAsync(
                item => item.SosRequestId == confirmation.SosRequestId, cancellationToken);
            var assignments = await dbContext.RescueRequests
                .Where(item => item.SosRequestId == confirmation.SosRequestId && item.Status == "reserved")
                .ToListAsync(cancellationToken);
            Complete(sos, confirmation, assignments, utcNow, "auto_closed");
            var demotedSupporterUserIds = await FinalizePendingDemotionsAsync(
                assignments, utcNow, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            results.Add(new SosCompletionDecisionResult(
                confirmation,
                sos.RequesterUserId,
                assignments.Select(item => item.SupporterUserId).Distinct().ToArray(),
                true,
                true,
                demotedSupporterUserIds));
        }
        return results;
    }

    private static void Complete(
        SosRequest sos,
        SosCompletionConfirmation confirmation,
        IReadOnlyCollection<RescueRequest> assignments,
        DateTime completedAt,
        string outcome)
    {
        confirmation.Status = outcome;
        confirmation.RespondedAt = completedAt;
        sos.Status = "resolved";
        sos.ClosedAt = completedAt;
        sos.CloseReasonCode = "safe";
        sos.CloseReasonDetail = outcome == "auto_closed"
            ? "Automatically completed because the Customer did not respond within five minutes."
            : "Customer confirmed that support was completed.";
        foreach (var assignment in assignments)
        {
            assignment.Status = "completed";
            assignment.CompletedAt = completedAt;
            if (!string.IsNullOrWhiteSpace(assignment.CompletionImageUrl))
                assignment.RewardReviewStatus = "pending";
        }
    }

    private async Task<IReadOnlyList<Guid>> FinalizePendingDemotionsAsync(
        IReadOnlyCollection<RescueRequest> assignments,
        DateTime completedAt,
        CancellationToken cancellationToken)
    {
        var demotedUserIds = new List<Guid>();
        foreach (var assignment in assignments)
        {
            var user = await dbContext.AppUsers
                .Include(item => item.SupporterPerformance)
                .SingleAsync(item => item.AppUserId == assignment.SupporterUserId, cancellationToken);
            if (user.SupporterPerformance is null) continue;
            var wasPending = string.Equals(
                user.SupporterStatus, "demotion_pending", StringComparison.OrdinalIgnoreCase);
            await SupporterLifecyclePersistence.FinalizePendingDemotionAsync(
                dbContext, user, user.SupporterPerformance, assignment.RescueRequestId,
                completedAt, cancellationToken);
            if (wasPending && string.Equals(
                    user.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase))
                demotedUserIds.Add(user.AppUserId);
        }
        return demotedUserIds.Distinct().ToArray();
    }
}
