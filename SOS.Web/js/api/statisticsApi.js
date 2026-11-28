import { apiClient } from './apiClient.js';
const query = filters => new URLSearchParams(Object.entries(filters).filter(([, v]) => v != null && v !== '')).toString();
export const statisticsApi = {
  mapOverview: (filters, options) => apiClient.get(`/statistics/map/overview?${query(filters)}`, options),
  mapDetail: (kind, filters, options) => apiClient.get(`/statistics/map/${encodeURIComponent(kind)}?${query(filters)}`, options),
  dispatcherOverview: (filters, options) => apiClient.get(`/statistics/dispatcher/overview?${query(filters)}`, options),
  overview: (filters, options) => apiClient.get(`/statistics?${query(filters)}`, options),
  detail: (kind, filters, options) => apiClient.get(`/statistics/${encodeURIComponent(kind)}?${query(filters)}`, options),
};
