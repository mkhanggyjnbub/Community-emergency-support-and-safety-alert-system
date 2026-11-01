import { supporterPerformanceApi } from '../api/supporterPerformanceApi.js';

function dataOf(response, label) {
  const data = response?.data ?? response?.Data;
  if (response?.success !== true || !data) throw new Error(`Unexpected ${label} response.`);
  return data;
}

export const supporterPerformanceService = {
  async getPoints(targetUserId = null) {
    return dataOf(await supporterPerformanceApi.getPoints(targetUserId), 'support point');
  },
  async getPerformance(targetUserId = null) {
    return dataOf(await supporterPerformanceApi.getPerformance(targetUserId), 'supporter performance');
  },
  async getHistory(options = {}) {
    const data = dataOf(await supporterPerformanceApi.getHistory(options), 'support point history');
    if (!Array.isArray(data.items)) throw new Error('Unexpected support point history response.');
    return data;
  },
  async updatePoints({ targetUserId, pointDelta, reason, idempotencyKey }) {
    const normalizedReason = reason?.trim() ?? '';
    if (!targetUserId) throw new Error('Target Supporter is required.');
    if (!Number.isInteger(pointDelta) || pointDelta === 0) throw new Error('Point change must be a non-zero integer.');
    if (normalizedReason.length < 5 || normalizedReason.length > 500) throw new Error('Reason must contain between 5 and 500 characters.');
    return dataOf(await supporterPerformanceApi.updatePoints({
      targetUserId,
      pointDelta,
      reason: normalizedReason,
      idempotencyKey,
    }), 'support point update');
  },
  async requestRestore(supportPointHistoryId, requestContent) {
    const content = requestContent?.trim() ?? '';
    if (!supportPointHistoryId) throw new Error('Support point history is required.');
    if (content.length < 10 || content.length > 2000) throw new Error('Reason must contain between 10 and 2000 characters.');
    return dataOf(
      await supporterPerformanceApi.createRestoreRequest(supportPointHistoryId, content),
      'support point restore request',
    );
  },
};
