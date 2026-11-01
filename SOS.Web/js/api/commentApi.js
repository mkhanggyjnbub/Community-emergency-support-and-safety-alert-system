import { apiClient } from "./apiClient.js";

export const commentApi = {
  list({ targetType, targetId, page = 1, pageSize = 10, sort = "newest", signal } = {}) {
    const query = new URLSearchParams({ targetType, targetId, page, pageSize, sort });
    return apiClient.get(`/comments?${query}`, { signal });
  },

  create(request) {
    return apiClient.post("/comments", request);
  },

  remove(commentId, reason = null) {
    return apiClient.request(`/comments/${encodeURIComponent(commentId)}`, {
      method: "DELETE",
      body: reason ? { reason } : undefined,
    });
  },

  report(commentId, reason) {
    return apiClient.post(`/comments/${encodeURIComponent(commentId)}/reports`, { reason });
  },
};
