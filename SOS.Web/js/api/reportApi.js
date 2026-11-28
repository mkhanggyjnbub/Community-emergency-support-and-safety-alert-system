import { apiClient } from "./apiClient.js";

function queryString(filters) {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(filters)) if (value !== '' && value != null) query.set(key, String(value));
  return query.toString();
}
export const reportApi = {
  getSubjects: (filters = {}, options = {}) => apiClient.get(`/report/subjects?${queryString(filters)}`, options),
  getSubjectReports: (type, id, filters = {}, options = {}) => apiClient.get(`/report/subjects/${encodeURIComponent(type)}/${encodeURIComponent(id)}?${queryString(filters)}`, options),
  getSubmissionAccess: () => apiClient.get("/report/submission-access"),
  submit: form => apiClient.post("/report/submit", form),
  getAll: () => apiClient.get("/report"),
  getParticipantProfile: (id, participant, options = {}) => apiClient.get(`/report/${encodeURIComponent(id)}/profiles/${encodeURIComponent(participant)}`, options),
  getTarget: (id, options = {}) => apiClient.get(`/report/${encodeURIComponent(id)}/target`, options),
  getById: (reportId, options = {}) => apiClient.get(`/report/${encodeURIComponent(reportId)}`, options),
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
