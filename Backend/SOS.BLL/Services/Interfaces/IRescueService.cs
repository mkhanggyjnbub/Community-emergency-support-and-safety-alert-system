using SOS.BLL.DTOs.Rescue;

namespace SOS.BLL.Services.Interfaces;

public interface IRescueService
{
    Task<IReadOnlyList<AvailableRescueResponse>> GetAvailableAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken = default);

    Task<RescueDetailResponse> GetDetailAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        CancellationToken cancellationToken = default);

    Task<RescueHistoryResponse> GetHistoryAsync(
        Guid supporterUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AcceptRescueResponse> AcceptAsync(
        Guid supporterUserId,
        Guid sosRequestId,
        CancellationToken cancellationToken = default);

    Task<CancelRescueResponse> CancelAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        CancelRescueRequest request,
        CancellationToken cancellationToken = default);

    Task<CreateAdditionalRescueResponse> CreateAdditionalRequestAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        CreateAdditionalRescueRequest request,
        CancellationToken cancellationToken = default);

    Task<SubmitRescueCompletionResponse> SubmitCompletionAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        SubmitRescueCompletionRequest request,
        CancellationToken cancellationToken = default);

    Task<RescueCompletionReviewPageResponse> GetPendingReviewsAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<RescueCompletionReviewItemResponse> GetReviewDetailAsync(
        Guid rescueRequestId,
        CancellationToken cancellationToken = default);

    Task<ReviewRescueCompletionResponse> ReviewCompletionAsync(
        Guid dispatcherStaffId,
        Guid rescueRequestId,
        ReviewRescueCompletionRequest request,
        CancellationToken cancellationToken = default);
}
