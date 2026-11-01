import { apiClient } from "./apiClient.js";

export const reportApi = {
  getAll: () => apiClient.get("/report"),
  getCommentReports({ commentId, status = "pending", page = 1, pageSize = 100 } = {}) {
    const query = new URLSearchParams({ status, page, pageSize });
    if (commentId) query.set("commentId", commentId);
    return apiClient.get(`/report/comments?${query}`);
  },
  reviewCommentReport(reportId, status, reviewNote = null) {
    return apiClient.patch(`/report/${encodeURIComponent(reportId)}`, { status, reviewNote });
  },
};
