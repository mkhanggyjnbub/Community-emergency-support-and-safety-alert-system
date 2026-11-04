import { apiClient } from "./apiClient.js";

function withQuery(path, query = {}) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== null && value !== "" && value !== "all") {
      params.set(key, String(value));
    }
  }
  const queryString = params.toString();
  return queryString ? `${path}?${queryString}` : path;
}

export const notificationApi = {
  getAll: () => apiClient.get("/notifications"),
  searchReceived: (query) => apiClient.get(withQuery("/notifications/managed/received", query)),
  getDetail: (notificationId) => apiClient.get(`/notifications/${encodeURIComponent(notificationId)}`),
  delete: (notificationId) => apiClient.delete(`/notifications/${encodeURIComponent(notificationId)}`),
  getCreated: () => apiClient.get("/notifications/created"),
  searchCreated: (query) => apiClient.get(withQuery("/notifications/managed/created", query)),
  getCreatedDetail: (notificationId) => apiClient.get(`/notifications/created/${encodeURIComponent(notificationId)}`),
  deleteCreated: (notificationId) => apiClient.delete(`/notifications/created/${encodeURIComponent(notificationId)}`),
  create: (request) => apiClient.post("/notifications/created", request),
  updateScheduled: (notificationId, request) => apiClient.put(`/notifications/created/${encodeURIComponent(notificationId)}`, request),
};
