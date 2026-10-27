import { apiClient } from "./apiClient.js";

export const contactSettingsApi = {
  getSettings: () => apiClient.get("/contacts/settings"),
};
