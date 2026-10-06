import { apiClient } from "./apiClient.js";

export const profileApi = {
  get: () => apiClient.get("/profile"),
  update: (formData) => apiClient.put("/profile", formData),
};
