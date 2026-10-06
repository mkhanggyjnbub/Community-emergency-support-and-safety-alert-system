import { apiClient } from "./apiClient.js";

export const contactSettingsApi = {
  getSettings: () => apiClient.get("/contacts/settings"),
  saveSettings: (body) => apiClient.put("/contacts/settings", body),
};
