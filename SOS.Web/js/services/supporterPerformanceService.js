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
  async getRestoreRequests(options = {}) {
    const data = dataOf(
      await supporterPerformanceApi.getRestoreRequests(options),
      'support point restore request list',
    );
    if (!Array.isArray(data.items)) {
      throw new Error('Unexpected support point restore request list response.');
    }
    return data;
  },
  async getRestoreRequestById(restoreRequestId) {
    if (!restoreRequestId) throw new Error('Restore request ID is required.');
    return dataOf(
      await supporterPerformanceApi.getRestoreRequestById(restoreRequestId),
      'support point restore request detail',
    );
  },
  async reviewRestoreRequest(restoreRequestId, { decision, restoredPoints, reviewNote }) {
    if (!restoreRequestId) throw new Error('Restore request ID is required.');
    const normalizedDecision = decision?.trim().toLowerCase();
    const normalizedNote = reviewNote?.trim() ?? '';
    if (!['approved', 'rejected'].includes(normalizedDecision)) {
      throw new Error('Decision must be approved or rejected.');
    }
    if (normalizedNote.length < 5 || normalizedNote.length > 1000) {
      throw new Error('Review note must contain between 5 and 1000 characters.');
    }
    const normalizedPoints = normalizedDecision === 'approved'
      ? Number(restoredPoints)
      : null;
    if (normalizedDecision === 'approved' &&
        (!Number.isInteger(normalizedPoints) || normalizedPoints < 1)) {
      throw new Error('Restored points must be a positive whole number.');
    }
    return dataOf(
      await supporterPerformanceApi.reviewRestoreRequest(restoreRequestId, {
        decision: normalizedDecision,
        restoredPoints: normalizedPoints,
        reviewNote: normalizedNote,
      }),
      'support point restore request review',
    );
  },
};
