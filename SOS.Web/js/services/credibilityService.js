import { credibilityApi } from "../api/credibilityApi.js";

function dataOf(response, operation) {
  if (response?.success !== true || !response.data) {
    throw new Error(`Unexpected response while ${operation}.`);
  }
  return response.data;
}

export const credibilityService = {
  async getCurrent(targetUserId) {
    const data = dataOf(await credibilityApi.getCurrent(targetUserId), "loading credibility");
    if (!Number.isFinite(data.credibilityScore)) {
      throw new Error("The credibility score response is invalid.");
    }
    return data;
  },

  async updatePoints({ targetUserId, pointDelta, reason }) {
    const normalizedReason = reason?.trim() ?? "";
    if (!targetUserId) throw new Error("Target user is required.");
    if (!Number.isInteger(pointDelta) || pointDelta === 0) throw new Error("Point change must be a non-zero integer.");
    if (!normalizedReason) throw new Error("Reason for changing credibility is required.");
    return dataOf(await credibilityApi.updatePoints({
      targetUserId,
      pointDelta,
      reason: normalizedReason,
    }), "updating credibility");
  },

  async getHistory(options = {}) {
    const data = dataOf(await credibilityApi.getHistory(options), "loading credibility history");
    if (!Array.isArray(data.items)) {
      throw new Error("The credibility history response is invalid.");
    }
    return data;
  },

  async requestRestore(credibilityHistoryId, requestContent) {
    if (!credibilityHistoryId) throw new Error("Credibility history is required.");
    const content = requestContent?.trim() ?? "";
    if (content.length < 10 || content.length > 2000) {
      throw new Error("Lý do phải có từ 10 đến 2000 ký tự.");
    }
    return dataOf(
      await credibilityApi.createRestoreRequest(credibilityHistoryId, content),
      "requesting credibility restoration",
    );
  },
};
