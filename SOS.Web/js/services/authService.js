import { authApi } from "../api/authApi.js";
import { storage } from "../utils/storage.js";

export const authService = {
  async login(credentials) {
    const result = await authApi.login(credentials);
    if (result?.token) storage.set("accessToken", result.token);
    return result;
  },
  requestPasswordReset: (request) => authApi.requestPasswordReset(request),
  logout: () => storage.remove("accessToken"),
};
