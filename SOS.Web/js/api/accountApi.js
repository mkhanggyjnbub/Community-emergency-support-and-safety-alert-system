import { apiClient } from './apiClient.js';

const accountPath = (code, type) => `/account/${encodeURIComponent(code)}?type=${encodeURIComponent(type)}`;
export const accountApi = {
  getAccounts(type = 'user', filters = {}, options = {}) {
    const query = new URLSearchParams({ type, page: String(filters.page ?? 1), pageSize: String(filters.pageSize ?? 20) });
    for (const key of ['role', 'status', 'search', 'ekyc']) {
      if (filters[key] !== undefined && filters[key] !== null && filters[key] !== '') query.set(key, String(filters[key]));
    }
    return apiClient.get(`/account?${query}`, options);
  },
  getAccountDetail: (code, type = 'user') => apiClient.get(accountPath(code, type)),
  updateAccountBasicInfo: (code, type, data) => apiClient.put(`/account/${encodeURIComponent(code)}/basic-info?type=${encodeURIComponent(type)}`, data),
  updateAccountStatus: (code, type, data) => apiClient.put(`/account/${encodeURIComponent(code)}/status?type=${encodeURIComponent(type)}`, data),
  updateCredibilityScore: (code, data) => apiClient.put(`/account/${encodeURIComponent(code)}/credibility-score`, data),
  createAccount: data => apiClient.post('/account', data),
};
