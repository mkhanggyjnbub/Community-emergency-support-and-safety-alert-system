import { apiClient } from "./apiClient.js";

export const authApi = {
  login: (credentials) => apiClient.post("/auth/login", credentials),
  requestPasswordReset: (request) => apiClient.post("/auth/forgot-password", request),
};
