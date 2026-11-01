import { apiClient } from "./apiClient.js";

export const profileApi = {
  getSosUser: (sosId, notificationId) => apiClient.get(`/profile/sos/${encodeURIComponent(sosId)}${notificationId ? `?notificationId=${encodeURIComponent(notificationId)}` : ''}`),
  get: () => apiClient.get("/profile"),
  update: (formData) => apiClient.put("/profile", formData),
};
