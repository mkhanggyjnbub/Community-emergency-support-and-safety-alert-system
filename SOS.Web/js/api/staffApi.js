import { apiClient } from "./apiClient.js";

export const staffApi = {
  getAll: () => apiClient.get("/staff"),
  getById: (id) => apiClient.get(`/staff/${id}`),
  create: (request) => apiClient.post("/staff", request),
  update: (id, request) => apiClient.put(`/staff/${id}`, request),
  updateStatus: (id, status) => apiClient.patch(`/staff/${id}/status`, { status }),
};
