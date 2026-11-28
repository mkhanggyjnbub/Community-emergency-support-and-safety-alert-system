import { credibilityApi } from "../api/credibilityApi.js";

function dataOf(response, operation) {
  if (response?.success !== true || !response.data) {
    throw new Error(`Unexpected response while ${operation}.`);
  }
  return response.data;
}

function responseData(response, label) {
  const data = response?.data ?? response?.Data;
  if (!data) throw new Error(`Unexpected ${label} response.`);
  return data;
}

export const credibilityService = {
  async getCurrent(targetUserId) {
    const data = dataOf(await credibilityApi.getCurrent(targetUserId), "loading credibility");
    if (!Number.isFinite(data.credibilityScore)) {
      throw new Error("The credibility score response is invalid.");
    }
    return data;
  },

  async fetchCurrentCredibility(targetUserId = null, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const response = await credibilityApi.getCurrentCredibility(targetUserId, headers);
    const data = responseData(response, "current credibility");
    if (!Number.isFinite(data.credibilityScore)) {
      throw new Error("Unexpected current credibility response.");
    }
    return data;
  },

  async updatePoints({ targetUserId, pointDelta, reason, idempotencyKey }) {
    const normalizedReason = reason?.trim() ?? "";
    if (!targetUserId) throw new Error("Target user is required.");
    if (!Number.isInteger(pointDelta) || pointDelta === 0) throw new Error("Point change must be a non-zero integer.");
    if (!normalizedReason) throw new Error("Reason for changing credibility is required.");
    return dataOf(await credibilityApi.updatePoints({
      targetUserId,
      pointDelta,
      reason: normalizedReason,
      idempotencyKey,
    }), "updating credibility");
  },

  async getHistory(options = {}) {
    const data = dataOf(await credibilityApi.getHistory(options), "loading credibility history");
    if (!Array.isArray(data.items)) {
      throw new Error("The credibility history response is invalid.");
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

  async fetchRestoreAccounts(params) {
    return responseData(await credibilityApi.getRestoreAccounts(params), "restore request account list");
  },

  async getRestoreRequestById(restoreRequestId) {
    return responseData(await credibilityApi.getRestoreRequestById(restoreRequestId), "restore request detail");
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

  async requestRestore(credibilityHistoryId, requestContent) {
    if (!credibilityHistoryId) throw new Error("Credibility history is required.");
    const content = requestContent?.trim() ?? "";
    if (content.length < 10 || content.length > 2000) {
      throw new Error("Reason must contain between 10 and 2000 characters.");
    }
    return dataOf(
      await credibilityApi.createRestoreRequest(credibilityHistoryId, content),
      "requesting credibility restoration",
    );
  },

  async getCheckInStatus() {
    return dataOf(await credibilityApi.getCheckInStatus(), "loading check-in status");
  },

  async checkIn() {
    return dataOf(await credibilityApi.checkIn(), "checking in");
  },

  async getAccessPreview(score) {
    const data = dataOf(await credibilityApi.getAccessPreview(score), "loading credibility access preview");
    if (data.score !== score || !Array.isArray(data.features)) throw new Error("The credibility preview response is invalid.");
    return data;
  },

  async getAccess(targetUserId = null, token = null) {
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const data = dataOf(
      await credibilityApi.getAccess(targetUserId, headers),
      "loading credibility access",
    );
    if (!Number.isFinite(data.score) || !Array.isArray(data.features)) {
      throw new Error("The credibility access response is invalid.");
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
      case "critical":
        return "badge-critical";
      default:
        return "badge-secondary";
    }
  },
};
