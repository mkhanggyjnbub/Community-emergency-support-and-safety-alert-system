import { apiClient } from "./apiClient.js";

export const authApi = {
  login: (credentials) => apiClient.post("/auth/login", credentials),
  register: (request) => apiClient.post("/auth/register", request),
  verifyEmail: (request) => apiClient.post("/auth/verify-email", request),
  verifyForgotPasswordOtp: (request) =>
    apiClient.post("/auth/verify-forgot-password-otp", request),
  resetPassword: (request) => apiClient.post("/auth/reset-password", request),
  session: () => apiClient.get("/auth/session"),
  changePassword: (request) => apiClient.post("/auth/change-password", request),
  logout: (request) => apiClient.post("/auth/logout", request),
  requestPasswordReset: (request) => apiClient.post("/auth/forgot-password", request),
};
