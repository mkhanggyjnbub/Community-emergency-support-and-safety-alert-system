import { apiClient } from "./apiClient.js";

export const reportApi = {
  submit: form => apiClient.post("/report/submit", form),
  getAll: () => apiClient.get("/report"),
  getById: (reportId) => apiClient.get(`/report/${encodeURIComponent(reportId)}`),
  updateStatus: (reportId, request) => apiClient.patch(`/report/${encodeURIComponent(reportId)}/status`, request),
  getCommentReports({ commentId, status = "pending", page = 1, pageSize = 100 } = {}) {
    const query = new URLSearchParams({ status, page, pageSize });
    if (commentId) query.set("commentId", commentId);
    return apiClient.get(`/report/comments?${query}`);
  },
  reviewCommentReport(reportId, status, reviewNote = null, expectedStatus, expectedReviewedAt = null) {
    return apiClient.patch(`/report/${encodeURIComponent(reportId)}`, { status, reviewNote, expectedStatus, expectedReviewedAt });
  },
};
