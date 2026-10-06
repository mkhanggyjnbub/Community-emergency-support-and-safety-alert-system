import { apiClient } from "./apiClient.js";

export const credibilityApi = {
  getCurrentCredibility(targetUserId = null, headers = {}) {
    const query = targetUserId ? `?targetUserId=${encodeURIComponent(targetUserId)}` : "";
    return apiClient.get(`/api/credibility/current${query}`, { headers });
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
    return apiClient.get(`/api/credibility/history${queryString}`, { headers });
  },

  updateCredibilityPoint(payload, headers = {}) {
    return apiClient.post("/api/credibility/update", payload, { headers });
  },
};
