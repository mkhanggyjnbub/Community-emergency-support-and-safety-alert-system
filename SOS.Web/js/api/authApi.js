import { apiClient } from "./apiClient.js";

export const authApi = {
  login: (credentials) => apiClient.post("/auth/login", credentials),
  changePassword: (request) => apiClient.post("/auth/change-password", request),
  logout: (request) => apiClient.post("/auth/logout", request),
  requestPasswordReset: (request) => apiClient.post("/auth/forgot-password", request),
};
