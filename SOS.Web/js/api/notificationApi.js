import { apiClient } from "./apiClient.js";

export const notificationApi = {
  getAll: () => apiClient.get("/notifications"),
  getDetail: (notificationId) => apiClient.get(`/notifications/${encodeURIComponent(notificationId)}`),
};
