import { apiClient } from "./apiClient.js";

export const rescueApi = {
  getAll: () => apiClient.get("/rescue"),
  accept: (sosRequestId) => apiClient.post(
    `/rescue/${encodeURIComponent(sosRequestId)}/accept`,
  ),
  getDetail: (rescueRequestId) => apiClient.get(
    `/rescue/${encodeURIComponent(rescueRequestId)}`,
  ),
  cancel: (rescueRequestId, reason) => apiClient.post(
    `/rescue/${encodeURIComponent(rescueRequestId)}/cancel`,
    { reason },
  ),
  getHistory: (page = 1, pageSize = 20) => apiClient.get(
    `/rescue/history?page=${encodeURIComponent(page)}&pageSize=${encodeURIComponent(pageSize)}`,
  ),
  createAdditionalRequest: (rescueRequestId, reason, requestedSupporterCount) => apiClient.post(
    `/rescue/${encodeURIComponent(rescueRequestId)}/additional-support`,
    { reason, requestedSupporterCount },
  ),
  submitCompletion: (rescueRequestId, image) => {
    const form = new FormData();
    form.append("image", image, image.name || "rescue-completion.jpg");
    return apiClient.post(
      `/rescue/${encodeURIComponent(rescueRequestId)}/completion`,
      form,
      { timeoutMs: 35_000 },
    );
  },
  getPendingReviews: (page = 1, pageSize = 20) => apiClient.get(
    `/rescue-reviews?page=${encodeURIComponent(page)}&pageSize=${encodeURIComponent(pageSize)}`,
  ),
  getReviewDetail: (rescueRequestId) => apiClient.get(
    `/rescue-reviews/${encodeURIComponent(rescueRequestId)}`,
  ),
  reviewCompletion: (rescueRequestId, approved, note, overridePairLimit, overrideReason) => apiClient.post(
    `/rescue-reviews/${encodeURIComponent(rescueRequestId)}/decision`,
    { approved, note, overridePairLimit, overrideReason },
  ),
};
