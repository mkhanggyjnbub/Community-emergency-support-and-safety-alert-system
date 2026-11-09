import { apiClient } from './apiClient.js';
const query = values => new URLSearchParams(Object.entries(values).filter(([,v]) => v !== '' && v !== null && v !== undefined));
export const supporterCoordinationApi = {
 list: values => apiClient.get(`/supporters?${query(values)}`),
 nearby: values => apiClient.get(`/supporters/nearby?${query(values)}`),
 sos: () => apiClient.get('/supporters/active-sos'),
 assignments: sosRequestId => apiClient.get(`/supporters/assignments?${query({sosRequestId})}`),
 assign: payload => apiClient.post('/supporters/assignments', payload),
};
