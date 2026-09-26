import { apiClient } from "./apiClient.js";

export const rescueApi = {
  getAll: () => apiClient.get("/rescue"),
  getById: (id) => apiClient.get(`/rescue/${id}`),
};
