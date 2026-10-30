import { apiClient } from "./apiClient.js";

export const authApi = {
  googleLoginUser: (request) => apiClient.post("/auth/google_user", request),
  googleLoginStaff: (request) => apiClient.post("/auth/google_staff", request),
  loginUser: (credentials) => apiClient.post("/auth/login_user", credentials),
  loginStaff: (credentials) => apiClient.post("/auth/login_staff", credentials),
  register: (request) => apiClient.post("/auth/register", request),
  resendRegistrationOtp: (request) => apiClient.post("/auth/resend-registration-otp", request),
  refresh: (request) => apiClient.post("/auth/refresh", request),
  resetPassword: (request) => apiClient.post("/auth/reset-password", request),
  verifyEmail: (request) => apiClient.post("/auth/verify-email", request),
  verifyForgotPasswordOtp: (request) => apiClient.post("/auth/verify-forgot-password-otp", request),
  session: () => apiClient.get("/auth/session"),
  changePassword: (request) => apiClient.post("/auth/change-password", request),
  logout: (request) => apiClient.post("/auth/logout", request),
  requestPasswordReset: (request) => apiClient.post("/auth/forgot-password", request),
};
