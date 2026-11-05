import { apiClient } from './apiClient.js';
export const ekycApi = {
  configuration: () => apiClient.get('/ekyc/configuration'),
  latest: () => apiClient.get('/ekyc/sessions/latest'),
  get: id => apiClient.get(`/ekyc/sessions/${encodeURIComponent(id)}`),
  create: body => apiClient.post('/ekyc/sessions', body),
  submit: (id, form) => apiClient.post(`/ekyc/sessions/${encodeURIComponent(id)}/images`, form),
};
