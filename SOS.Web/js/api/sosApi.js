import { apiClient } from "./apiClient.js";

export const sosApi = {
  getActive: () => apiClient.get("/sosrequest/active"),
  getById: (id) => apiClient.get(`/sosrequest/${id}`),
};
