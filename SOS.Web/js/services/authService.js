import { authApi } from "../api/authApi.js";
import { storage } from "../utils/storage.js";

const webRoot = new URL("../../", import.meta.url);
const destinations = Object.freeze({
  Customer: "pages/safety-circle/safety-circle.html",
  Supporter: "pages/rescue/rescue-management.html",
  Administrator: "pages/dashboard/dashboard.html",
  MapModerator: "pages/map/map.html",
  Dispatcher: "pages/sos/sos-monitoring.html",
});

export function loginPage(loginType, baseUrl = webRoot) {
  return new URL(`pages/auth/${loginType === "STAFF" ? "staff" : "user"}_login.html`, baseUrl).href;
}

export function roleDestination(session, baseUrl = webRoot) {
  const expectedType = ["Customer", "Supporter"].includes(session?.role) ? "USER" : "STAFF";
  const path = destinations[session?.role];
  return path && session.loginType === expectedType ? new URL(path, baseUrl).href : null;
}

export const authService = {
  register: (request) => authApi.register(request),
  verifyEmail: (request) => authApi.verifyEmail(request),
  verifyForgotPasswordOtp: (request) => authApi.verifyForgotPasswordOtp(request),
  resetPassword: (request) => authApi.resetPassword(request),
  async login(credentials) {
    storage.remove("accessToken");
    const response = await authApi.login(credentials);
    const result = response?.data;
    const expiresAt = Date.parse(result?.expiresAt);
    if (response?.success !== true || !result?.token || result.loginType !== credentials.loginType
        || !result.userId || !Number.isFinite(expiresAt) || expiresAt <= Date.now()) {
      throw new Error("The login response is invalid.");
    }

    storage.set("accessToken", result.token);
    try {
      const session = await this.getSession();
      if (!session || session.loginType !== credentials.loginType
          || session.userId !== result.userId || !roleDestination(session)) {
        throw new Error("The account role is not supported.");
      }
      return session;
    } catch (error) {
      storage.remove("accessToken");
      throw error;
    }
  },
  async getSession() {
    if (!storage.get("accessToken")) return null;
    try {
      const response = await authApi.session();
      const session = response?.data;
      if (response?.success !== true || !session?.userId || !roleDestination(session)) {
        storage.remove("accessToken");
        return null;
      }
      return session;
    } catch (error) {
      if (error.status === 401 || error.status === 403) storage.remove("accessToken");
      throw error;
    }
  },
  changePassword: (request) => authApi.changePassword(request),
  requestPasswordReset: (request) => authApi.requestPasswordReset(request),
  async logout() {
    const token = storage.get("accessToken");
    try {
      if (token) await authApi.logout({ token });
    } finally {
      storage.remove("accessToken");
    }
  },
};
