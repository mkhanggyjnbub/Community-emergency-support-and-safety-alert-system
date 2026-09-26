import { apiClient } from "./apiClient.js";

export const notificationApi = {
  getAll: () => apiClient.get("/notification"),
};
