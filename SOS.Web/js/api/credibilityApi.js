import { apiClient } from "./apiClient.js";

export const credibilityApi = {
  getCurrent(targetUserId) {
    const query = new URLSearchParams();
    if (targetUserId) query.set("targetUserId", targetUserId);
    const suffix = query.size ? `?${query.toString()}` : "";
    return apiClient.get(`/credibility/current${suffix}`);
  },

  getHistory({ pageNumber = 1, pageSize = 10 } = {}) {
    const query = new URLSearchParams({
      pageNumber: String(pageNumber),
      pageSize: String(pageSize),
    });
    return apiClient.get(`/credibility/history?${query.toString()}`);
  },

  createRestoreRequest(credibilityHistoryId, requestContent) {
    return apiClient.post("/credibility/restore-requests", {
      credibilityHistoryId,
      requestContent,
    });
  },

  updatePoints(request) {
    return apiClient.post("/credibility/update", request);
  },
};
