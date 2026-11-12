import { apiClient } from './apiClient.js';

function query(targetUserId = null, extra = {}) {
  const params = new URLSearchParams(extra);
  if (targetUserId) params.set('targetUserId', targetUserId);
  return params.size ? `?${params}` : '';
}

export const supporterPerformanceApi = {
  getPoints(targetUserId = null) {
    return apiClient.get(`/supporter-performance/points${query(targetUserId)}`);
  },
  getPerformance(targetUserId = null) {
    return apiClient.get(`/supporter-performance${query(targetUserId)}`);
  },
  getHistory({ targetUserId = null, pageNumber = 1, pageSize = 10 } = {}) {
    return apiClient.get(`/supporter-performance/history${query(targetUserId, { pageNumber, pageSize })}`);
  },
  updatePoints(payload) {
    return apiClient.post('/supporter-performance/points', payload);
  },
  createRestoreRequest(supportPointHistoryId, requestContent) {
    return apiClient.post('/supporter-performance/restore-requests', {
      supportPointHistoryId,
      requestContent,
    });
  },
  getRestoreRequests({ requesterUserId = null, status = null, pageNumber = 1, pageSize = 10 } = {}) {
    const params = new URLSearchParams({ pageNumber, pageSize });
    if (requesterUserId) params.set('requesterUserId', requesterUserId);
    if (status) params.set('status', status);
    return apiClient.get(`/supporter-performance/restore-requests?${params}`);
  },
  getRestoreRequestById(restoreRequestId) {
    return apiClient.get(
      `/supporter-performance/restore-requests/${encodeURIComponent(restoreRequestId)}`,
    );
  },
  reviewRestoreRequest(restoreRequestId, payload) {
    return apiClient.post(
      `/supporter-performance/restore-requests/${encodeURIComponent(restoreRequestId)}/review`,
      payload,
    );
  },
};
