import { authApi } from "../api/authApi.js";
import { authSession } from "../utils/authSession.js";
import { storage } from "../utils/storage.js";

export const authService = {
  async login(credentials) {
    const response = await authApi.login(credentials);
    const result = response?.data;
    if (result?.token) authSession.save(result);
    return result;
  },
  changePassword: (request) => authApi.changePassword(request),
  requestPasswordReset: (request) => authApi.requestPasswordReset(request),
  async logout() {
    const token = storage.get("accessToken");
    try {
      if (token) await authApi.logout({ token });
    } finally {
      authSession.clear();
    }
  },
};
