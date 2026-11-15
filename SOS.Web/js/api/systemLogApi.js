import { apiClient } from './apiClient.js';
export const systemLogApi = {
  list: params => apiClient.get(`/systemlog?${new URLSearchParams(Object.entries(params).filter(([,value]) => value !== '' && value != null))}`),
};
