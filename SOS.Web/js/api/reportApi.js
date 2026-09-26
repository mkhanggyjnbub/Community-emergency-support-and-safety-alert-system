import { apiClient } from "./apiClient.js";

export const reportApi = {
  getAll: () => apiClient.get("/report"),
};
