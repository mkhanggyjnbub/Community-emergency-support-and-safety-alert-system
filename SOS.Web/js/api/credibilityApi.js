import { apiClient } from "./apiClient.js";

export const credibilityApi = {
  getCurrent(targetUserId) {
    return this.getCurrentCredibility(targetUserId);
  },

  getHistory({ pageNumber = 1, pageSize = 10 } = {}) {
    return this.getCredibilityHistory({ pageNumber, pageSize });
  },

  createRestoreRequest(credibilityHistoryId, requestContent) {
    return apiClient.post("/credibility/restore-requests", {
      credibilityHistoryId,
      requestContent,
    });
  },

  getCheckInStatus() {
    return apiClient.get("/credibility/check-in");
  },

  checkIn() {
    return apiClient.post("/credibility/check-in");
  },

  getAccessPreview(score) {
    return apiClient.get(`/credibility/access/preview?score=${encodeURIComponent(score)}`);
  },

  getAccess(targetUserId = null, headers = {}) {
    const path = targetUserId
      ? `/credibility/users/${encodeURIComponent(targetUserId)}/access`
      : "/credibility/access";
    return apiClient.get(path, { headers });
  },

  updatePoints(request) {
    return this.updateCredibilityPoint(request);
  },

  getCurrentCredibility(targetUserId = null, headers = {}) {
    const query = targetUserId ? `?targetUserId=${encodeURIComponent(targetUserId)}` : "";
    return apiClient.get(`/credibility/current${query}`, { headers });
  },

  getCredibilityHistory(params = {}, headers = {}) {
    const queryParts = [];
    if (params.targetUserId) queryParts.push(`targetUserId=${encodeURIComponent(params.targetUserId)}`);
    if (params.pageNumber) queryParts.push(`pageNumber=${encodeURIComponent(params.pageNumber)}`);
    if (params.pageSize) queryParts.push(`pageSize=${encodeURIComponent(params.pageSize)}`);
    if (params.fromDate) queryParts.push(`fromDate=${encodeURIComponent(params.fromDate)}`);
    if (params.toDate) queryParts.push(`toDate=${encodeURIComponent(params.toDate)}`);
    if (params.searchReason) queryParts.push(`searchReason=${encodeURIComponent(params.searchReason)}`);

    const queryString = queryParts.length > 0 ? `?${queryParts.join("&")}` : "";
    return apiClient.get(`/credibility/history${queryString}`, { headers });
  },

  updateCredibilityPoint(payload, headers = {}) {
    return apiClient.post("/credibility/update", payload, { headers });
  },

  getRestoreAccounts({ status, search, pageNumber = 1, pageSize = 20 }) {
    const query = new URLSearchParams({ pageNumber, pageSize });
    if (status) query.set("status", status);
    if (search) query.set("search", search);
    return apiClient.get(`/credibility/restore-requests/accounts?${query}`);
  },

  getRestoreRequestById(restoreRequestId) {
    return apiClient.get(`/credibility/restore-requests/${encodeURIComponent(restoreRequestId)}`);
  },

  getRestoreRequests(params = {}, headers = {}) {
    const query = new URLSearchParams();
    if (params.targetUserId) query.set("targetUserId", params.targetUserId);
    if (params.status) query.set("status", params.status);
    if (params.pageNumber) query.set("pageNumber", params.pageNumber);
    if (params.pageSize) query.set("pageSize", params.pageSize);
    const queryString = query.size > 0 ? `?${query}` : "";
    return apiClient.get(`/credibility/restore-requests${queryString}`, { headers });
  },

  reviewRestoreRequest(restoreRequestId, payload, headers = {}) {
    return apiClient.post(
      `/credibility/restore-requests/${encodeURIComponent(restoreRequestId)}/review`,
      payload,
      { headers },
    );
  },
};
