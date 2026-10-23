import { apiClient } from "./apiClient.js";

export const contactApi = {
  getContacts: () => apiClient.get("/contacts"),
};
