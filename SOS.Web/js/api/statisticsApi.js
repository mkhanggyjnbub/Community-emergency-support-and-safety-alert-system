import { apiClient } from './apiClient.js';
const query = filters => new URLSearchParams(Object.entries(filters).filter(([, v]) => v != null && v !== '')).toString();
export const statisticsApi = {
  overview: (filters, options) => apiClient.get(`/statistics?${query(filters)}`, options),
  detail: (kind, filters, options) => apiClient.get(`/statistics/${encodeURIComponent(kind)}?${query(filters)}`, options),
};
