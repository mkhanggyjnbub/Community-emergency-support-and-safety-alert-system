import { credibilityApi } from "../api/credibilityApi.js";

function responseData(response, label) {
  const data = response?.data ?? response?.Data;
  if (!data) throw new Error(`Unexpected ${label} response.`);
  return data;
}

export const credibilityService = {
  async fetchCurrentCredibility(targetUserId = null, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.getCurrentCredibility(targetUserId, headers);
    const data = responseData(response, "current credibility");
    if (!Number.isFinite(data.credibilityScore)) {
      throw new Error("Unexpected current credibility response.");
    }
    return data;
  },

  async fetchCredibilityHistory(params = {}, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.getCredibilityHistory(params, headers);
    const data = responseData(response, "credibility history");
    if (!Array.isArray(data.items)) throw new Error("Unexpected credibility history response.");
    return data;
  },

  async updateCredibilityPoint(payload, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.updateCredibilityPoint(payload, headers);
    return responseData(response, "credibility update");
  },

  async fetchRestoreRequests(params = {}, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.getRestoreRequests(params, headers);
    const data = responseData(response, "credibility restore request list");
    if (!Array.isArray(data.items)) {
      throw new Error("Unexpected credibility restore request list response.");
    }
    return data;
  },

  async reviewRestoreRequest(restoreRequestId, payload, token = null) {
    if (!restoreRequestId) throw new Error("Restore request ID is required.");
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.reviewRestoreRequest(restoreRequestId, payload, headers);
    return responseData(response, "credibility restore request review");
  },

  getStatusBadgeClass(status) {
    switch ((status || "").toLowerCase()) {
      case "excellent":
        return "badge-excellent";
      case "good":
        return "badge-good";
      case "warning":
        return "badge-warning";
      case "restricted":
        return "badge-restricted";
      case "banned":
        return "badge-banned";
      default:
        return "badge-secondary";
    }
  },
};
