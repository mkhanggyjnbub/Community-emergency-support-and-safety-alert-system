import { apiClient } from "./apiClient.js";

export const rescueApi = {
  getAll: () => apiClient.get("/rescue"),
  accept: (sosRequestId) => apiClient.post(
    `/rescue/${encodeURIComponent(sosRequestId)}/accept`,
  ),
  getDetail: (rescueRequestId) => apiClient.get(
    `/rescue/${encodeURIComponent(rescueRequestId)}`,
  ),
  getHistory: (page = 1, pageSize = 20) => apiClient.get(
    `/rescue/history?page=${encodeURIComponent(page)}&pageSize=${encodeURIComponent(pageSize)}`,
  ),
};
