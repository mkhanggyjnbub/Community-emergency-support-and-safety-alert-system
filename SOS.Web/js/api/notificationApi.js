import { apiClient } from "./apiClient.js";

export const notificationApi = {
  getAll: () => apiClient.get("/notifications"),
  getDetail: (notificationId) => apiClient.get(`/notifications/${encodeURIComponent(notificationId)}`),
  delete: (notificationId) => apiClient.delete(`/notifications/${encodeURIComponent(notificationId)}`),
  getCreated: () => apiClient.get("/notifications/created"),
  getCreatedDetail: (notificationId) => apiClient.get(`/notifications/created/${encodeURIComponent(notificationId)}`),
  deleteCreated: (notificationId) => apiClient.delete(`/notifications/created/${encodeURIComponent(notificationId)}`),
  create: (request) => apiClient.post("/notifications/created", request),
  updateScheduled: (notificationId, request) => apiClient.put(`/notifications/created/${encodeURIComponent(notificationId)}`, request),
};
