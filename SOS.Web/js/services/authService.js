import { authApi } from "../api/authApi.js";
import { profileService } from './profileService.js';
import { storage } from "../utils/storage.js";
import { validator } from "../utils/validator.js";
import { clearAuthSession, getAuthGeneration } from "../api/apiClient.js";
import { getCachedSession, setCachedSession, invalidateSessionCache, sessionIdentity } from "./sessionCache.js";

let sessionVerification = null;
let retryNotBefore = 0;
let retryIdentity = null;

const webRoot = new URL("../../", import.meta.url);
const destinations = Object.freeze({
  Customer: "index.html",
  Supporter: "pages/rescue/rescue-management.html",
  Administrator: "pages/dashboard/dashboard.html",
  MapModerator: "pages/dashboard/dashboard.html",
  Dispatcher: "pages/dashboard/dashboard.html",
});

export function loginPage(loginType, baseUrl = webRoot) {
  return new URL(`pages/auth/${loginType === "STAFF" ? "staff" : "user"}_login.html`, baseUrl).href;
}

export function roleDestination(session, baseUrl = webRoot) {
  const expectedType = ["Customer", "Supporter"].includes(session?.role) ? "USER" : "STAFF";
  const path = Object.hasOwn(destinations, session?.role) ? destinations[session.role] : null;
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
    clearAuthSession();
    const loginGeneration = getAuthGeneration();
    let deviceIdentifier = storage.get("loginDeviceIdentifier");
    if (!deviceIdentifier) {
      deviceIdentifier = crypto.randomUUID();
      storage.set("loginDeviceIdentifier", deviceIdentifier);
    }
    const request = { ...credentials, deviceIdentifier, deviceName: "Web browser", platform: "web" };
    const response = await (credentials.idToken ? authApi.googleLogin(request) : authApi.login(request));
    if (loginGeneration !== getAuthGeneration() || storage.get("accessToken")) {
      throw new Error("Session changed. Please try signing in again.");
    }
    const result = response?.data;
    if (credentials.idToken && result?.loginType && result.loginType !== credentials.loginType) {
      throw new Error("You do not have permission to access this application.");
    }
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
    const loginIdentity = sessionIdentity();
    try {
      const session = await this.getSession({ force: true });
      if (!session || session.loginType !== credentials.loginType
          || session.userId !== result.userId || !roleDestination(session)) {
        throw new Error("The account role is not supported.");
      }
      return session;
    } catch (error) {
      if (loginIdentity === sessionIdentity() && loginGeneration === getAuthGeneration()) clearAuthSession();
      throw error;
    }
  },
  async getSession({ force = false } = {}) {
    if (!storage.get("accessToken")) { invalidateSessionCache(); return null; }
    const identity = sessionIdentity();
    const generation = getAuthGeneration();
    const current = () => identity === sessionIdentity() && generation === getAuthGeneration()
      && Boolean(storage.get("accessToken"));
    if (!force) {
      const cached = getCachedSession(roleDestination);
      if (cached) return cached;
    }
    if (sessionVerification?.identity === identity && sessionVerification.generation === generation) return sessionVerification.promise;
    if (retryIdentity === identity && retryNotBefore > Date.now()) {
      throw Object.assign(new Error("Too many requests. Please wait a moment before trying again."),
        { status: 429, retryAfter: (retryNotBefore - Date.now()) / 1000 });
    }
    const pending = { identity, generation, promise: null };
    pending.promise = (async () => {
      try {
        const response = await authApi.session();
        if (!current()) throw Object.assign(new Error("Session changed. Please try again."), { sessionChanged: true });
        const session = response?.data;
        if (response?.success !== true || !session?.userId || !roleDestination(session)
            || session.userId !== storage.get("authUserId") || session.loginType !== storage.get("authLoginType")) {
          clearAuthSession();
          return null;
        }
        setCachedSession(session);
        retryNotBefore = 0;
        return session;
      } catch (error) {
        if (current()) {
          invalidateSessionCache();
          if (error.status === 401) clearAuthSession();
          if (error.status === 429) {
            retryIdentity = identity;
            retryNotBefore = Date.now() + Math.max(1, error.retryAfter || 5) * 1000;
            error.retryAfter = (retryNotBefore - Date.now()) / 1000;
          }
        }
        throw error;
      } finally {
        if (sessionVerification === pending) sessionVerification = null;
      }
    })();
    sessionVerification = pending;
    return pending.promise;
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
    // End the local session immediately, even while the server is offline.
    clearAuthSession();
    if (token) await authApi.logout({ token });
  },
};
