import { apiClient } from "./apiClient.js";

export const contactApi = {
  getContacts: () => apiClient.get("/contacts"),
  createContact: (body) => apiClient.post("/contacts", body),
  updateContact: (id, body) => apiClient.put(`/contacts/${encodeURIComponent(id)}`, body),
  deleteContact: (id) => apiClient.delete(`/contacts/${encodeURIComponent(id)}`),
};
