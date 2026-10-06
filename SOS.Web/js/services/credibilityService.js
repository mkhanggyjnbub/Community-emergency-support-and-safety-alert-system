import { credibilityApi } from "../api/credibilityApi.js";

export const credibilityService = {
  async fetchCurrentCredibility(targetUserId = null, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.getCurrentCredibility(targetUserId, headers);
    return response.data || response.Data;
  },

  async fetchCredibilityHistory(params = {}, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.getCredibilityHistory(params, headers);
    return response.data || response.Data;
  },

  async updateCredibilityPoint(payload, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.updateCredibilityPoint(payload, headers);
    return response.data || response.Data;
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
