import { apiClient } from './apiClient.js';
export const supporterRegistrationApi = {
  list: params => apiClient.get(`/supporter-registrations?${new URLSearchParams(params)}`),
  detail: id => apiClient.get(`/supporter-registrations/${encodeURIComponent(id)}`),
  approve: (id, reason) => apiClient.post(`/supporter-registrations/${encodeURIComponent(id)}/approve`, {reason}),
  reject: (id, reason) => apiClient.post(`/supporter-registrations/${encodeURIComponent(id)}/reject`, {reason}),
  state: () => apiClient.get('/supporter-registrations/me'),
  create: reason => apiClient.post('/supporter-registrations', {reason: reason.trim() || null}),
};
