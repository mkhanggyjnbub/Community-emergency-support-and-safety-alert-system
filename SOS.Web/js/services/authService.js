import { authApi } from "../api/authApi.js";
import { profileService } from './profileService.js';
import { storage } from "../utils/storage.js";
import { validator } from "../utils/validator.js";
import { clearAuthSession } from "../api/apiClient.js";

const webRoot = new URL("../../", import.meta.url);
const destinations = Object.freeze({
  Customer: "index.html",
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
  async getPasswordStatus() {
    const status = await profileService.getProfile();
    if (typeof status?.hasPassword !== "boolean" || typeof status?.isGoogleLinked !== "boolean") {
      throw new Error("Could not determine account password status. Please retry.");
    }
    return status;
  },
  register: (request) => authApi.register(request),
  verifyEmail: (request) => authApi.verifyEmail(request),
  verifyForgotPasswordOtp: (request) => authApi.verifyForgotPasswordOtp(request),
  resetPassword: (request) => authApi.resetPassword(request),
  googleLogin(idToken, existingPassword, loginType = "USER") {
    return this.login({ idToken, existingPassword, loginType });
  },
  async login(credentials) {
    if (!["USER", "STAFF"].includes(credentials.loginType)) {
      throw new Error("Unsupported login type.");
    }
    clearAuthSession();
    let deviceIdentifier = storage.get("loginDeviceIdentifier");
    if (!deviceIdentifier) {
      deviceIdentifier = crypto.randomUUID();
      storage.set("loginDeviceIdentifier", deviceIdentifier);
    }
    const request = { ...credentials, deviceIdentifier, deviceName: "Web browser", platform: "web" };
    const { loginType, ...loginRequest } = request;
    const response = await (credentials.idToken
      ? loginType === "USER"
        ? authApi.googleLoginUser(loginRequest)
        : authApi.googleLoginStaff(loginRequest)
      : loginType === "USER"
        ? authApi.loginUser(loginRequest)
        : authApi.loginStaff(loginRequest));
    const result = response?.data;
    const expiresAt = Date.parse(result?.expiresAt);
    if (response?.success !== true || !result?.token || !result.refreshToken || result.loginType !== credentials.loginType
        || !result.userId || !Number.isFinite(expiresAt) || expiresAt <= Date.now()) {
      throw new Error("The login response is invalid.");
    }

    storage.set("accessToken", result.token);
    storage.set("refreshToken", result.refreshToken);
    storage.set("authUserId", result.userId);
    storage.set("authLoginType", result.loginType);
    storage.set("authSessionId", crypto.randomUUID());
    try {
      const session = await this.getSession();
      if (!session || session.loginType !== credentials.loginType
          || session.userId !== result.userId || !roleDestination(session)) {
        throw new Error("The account role is not supported.");
      }
      return session;
    } catch (error) {
      clearAuthSession();
      throw error;
    }
  },
  async getSession() {
    if (!storage.get("accessToken")) return null;
    try {
      const response = await authApi.session();
      const session = response?.data;
      if (response?.success !== true || !session?.userId || !roleDestination(session)) {
        clearAuthSession();
        return null;
      }
      return session;
    } catch (error) {
      if (error.status === 401 || error.status === 403) clearAuthSession();
      throw error;
    }
  },
  async register({ fullName, phone, email, password, confirmPassword }) {
    if (!validator.isRequired(fullName)) throw new Error("Full name is required.");
    if (!validator.isPhone(phone)) throw new Error("Phone number is not valid.");
    if (!validator.isEmail(email?.trim())) throw new Error("Email is not valid.");
    if (!validator.isStrongPassword(password)) {
      throw new Error("Password must be at least 8 characters with upper and lower case letters, a number and a special character.");
    }
    if (password !== confirmPassword) throw new Error("Passwords do not match.");

    const response = await authApi.register({
      fullName: fullName.trim(),
      phone: phone.trim(),
      email: email.trim(),
      password,
    });
    const challengeId = response?.data?.challengeId;
    if (!challengeId) throw new Error("The registration response is invalid.");
    sessionStorage.setItem("registration_challenge_id", challengeId);
    return response?.message;
  },
  async verifyEmail({ email, otp }) {
    if (!/^\d{6}$/.test(otp)) throw new Error("Please enter exactly 6 digits.");
    await authApi.verifyEmail({ email, otp, challengeId: sessionStorage.getItem("registration_challenge_id") });
    sessionStorage.removeItem("registration_challenge_id");
  },
  async resendRegistrationOtp({ email }) {
    const response = await authApi.resendRegistrationOtp({ email: email.trim(), challengeId: sessionStorage.getItem("registration_challenge_id") });
    if (!response?.data?.challengeId) throw new Error("The registration response is invalid.");
    sessionStorage.setItem("registration_challenge_id", response.data.challengeId);
    return response;
  },
  async verifyForgotPasswordOtp({ email, otp, loginType }) {
    if (!/^\d{6}$/.test(otp)) throw new Error("Please enter exactly 6 digits.");
    const response = await authApi.verifyForgotPasswordOtp({ email, otp, loginType });
    const resetToken = response?.data?.resetToken;
    if (!resetToken) throw new Error("The verification response is invalid.");
    return resetToken;
  },
  async changePassword(request) {
    await authApi.changePassword(request);
    clearAuthSession();
  },
  async resetPassword(request) {
    if (!validator.isStrongPassword(request.newPassword)) throw new Error("Password must contain upper and lower case letters, a number and a special character, and be at least 8 characters.");
    if (request.newPassword !== request.confirmPassword) throw new Error("Passwords do not match.");
    await authApi.resetPassword(request);
    clearAuthSession();
  },
  requestPasswordReset: (request) => authApi.requestPasswordReset(request),
  async logout() {
    const token = storage.get("accessToken");
    try {
      if (token) await authApi.logout({ token });
    } finally {
      clearAuthSession();
    }
  },
};
