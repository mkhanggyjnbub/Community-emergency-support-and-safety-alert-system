import { apiClient } from './apiClient.js';

export const penaltyAppealApi = {
  list(filters) {
    return apiClient.get(`/penalty-appeals/staff?${new URLSearchParams(filters)}`);
  },
  detail(id) {
    return apiClient.get(`/penalty-appeals/staff/${encodeURIComponent(id)}`);
  },
  review(id, decision) {
    return apiClient.patch(`/penalty-appeals/staff/${encodeURIComponent(id)}`, decision);
  },
};
