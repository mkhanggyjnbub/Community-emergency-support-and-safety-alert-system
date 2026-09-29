import { apiClient } from "./apiClient.js";

export const userApi = {
  getAll: () => apiClient.get("/user"),
  getById: (id) => apiClient.get(`/user/${id}`),
  updateStatus: (id, status) => apiClient.patch(`/user/${id}/status`, { status }),
};
