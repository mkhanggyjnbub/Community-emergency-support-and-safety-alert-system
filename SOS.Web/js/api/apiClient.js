import { API_CONFIG } from "../../config/apiConfig.js";
import { storage } from "../utils/storage.js";
import { invalidateSessionCache } from "../services/sessionCache.js";

let authGeneration = 0;
export const getAuthGeneration = () => authGeneration;

class ApiClient {
  constructor(baseUrl = API_CONFIG.baseUrl, timeoutMs = API_CONFIG.timeoutMs) {
    this.baseUrl = baseUrl;
    this.timeoutMs = timeoutMs;
    this.refreshPromise = null;
  }

  get(path, options) {
    return this.request(path, { ...options, method: "GET" });
  }

  post(path, body, options) {
    return this.request(path, { ...options, method: "POST", body });
  }

  put(path, body, options) {
    return this.request(path, { ...options, method: "PUT", body });
  }

  patch(path, body, options) {
    return this.request(path, { ...options, method: "PATCH", body });
  }

  delete(path, options) {
    return this.request(path, { ...options, method: "DELETE" });
  }

  getBlob(path, options = {}) {
    return this.request(path, { ...options, method: "GET", responseType: "blob" });
  }

  async request(path, {
    body,
    headers = {},
    responseType,
    preserveSessionOnUnauthorized = false,
    timeoutMs = this.timeoutMs,
    ...options
  } = {}, retried = false) {
    const isFormData = typeof FormData !== "undefined" && body instanceof FormData;
    const token = storage.get("accessToken");
    const generation = authGeneration;
    const sessionId = storage.get("authSessionId");
    const publicAuth = /^\/auth\/(google|login|register|refresh|verify-email|resend-registration-otp|forgot-password|verify-forgot-password-otp|reset-password)$/.test(path);
    const ensureCurrentSession = () => {
      if (!publicAuth && (generation !== authGeneration || sessionId !== storage.get("authSessionId"))) {
        const error = new Error("Session changed. Please try again.");
        error.sessionChanged = true;
        if (!storage.get("accessToken")) error.status = 401;
        throw error;
      }
    };
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(new DOMException("Request timed out.", "TimeoutError")), timeoutMs);
    const abort = () => controller.abort();
    if (options.signal?.aborted) controller.abort();
    options.signal?.addEventListener("abort", abort, { once: true });
    try {
      const response = await fetch(`${this.baseUrl}${path}`, {
        ...options,
        signal: controller.signal,
        headers: {
          Accept: responseType === "blob" ? "application/octet-stream" : "application/json",
          ...(body === undefined || isFormData ? {} : { "Content-Type": "application/json" }),
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
          ...headers,
        },
        body: body === undefined ? undefined : isFormData ? body : JSON.stringify(body),
      });
      ensureCurrentSession();
      if (response.status === 401 && token && !publicAuth && path !== "/auth/logout" && !retried && storage.get("refreshToken")) {
        if (storage.get("accessToken") === token) await this.refreshSession();
        ensureCurrentSession();
        if (storage.get("accessToken")) {
          return this.request(path, {
            body,
            headers,
            responseType,
            preserveSessionOnUnauthorized,
            timeoutMs,
            ...options,
          }, true);
        }
      }

      if (!response.ok) {
        let message = `API request failed with status ${response.status}.`;
        let errorBody = null;
        try {
          errorBody = await response.json();
          message = errorBody?.message || errorBody?.errors?.[0] || message;
        } catch {
          // Keep the HTTP status message for non-JSON responses.
        }
        ensureCurrentSession();
        const error = new Error(message);
        error.status = response.status;
        error.code = typeof errorBody?.code === "string" ? errorBody.code : null;
        error.data = errorBody?.data && typeof errorBody.data === "object"
          ? errorBody.data
          : null;
        const retryAfter = Number(response.headers.get("Retry-After") || errorBody?.retryAfterSeconds);
        if (Number.isFinite(retryAfter) && retryAfter > 0) error.retryAfter = retryAfter;
        else {
          const retryDate = Date.parse(response.headers.get("Retry-After"));
          if (Number.isFinite(retryDate)) error.retryAfter = Math.max(0, (retryDate - Date.now()) / 1000);
        }
        if (!publicAuth && [401, 403].includes(response.status)) invalidateSessionCache();
        if (response.status === 401 && !publicAuth && !preserveSessionOnUnauthorized
            && storage.get("accessToken") === token) clearAuthSession();
        throw error;
      }

      if (response.status === 204) return null;
      if (responseType === "blob") {
        const blob = await response.blob();
        ensureCurrentSession();
        return blob;
      }
      const responseText = await response.text();
      ensureCurrentSession();
      return responseText ? JSON.parse(responseText) : null;
    } catch (error) {
      if (controller.signal.aborted && !options.signal?.aborted) {
        const timeoutError = new Error("The server did not respond in time. Check that the Backend is running and try again.");
        timeoutError.status = 408;
        timeoutError.code = "REQUEST_TIMEOUT";
        throw timeoutError;
      }
      if (error instanceof TypeError) {
        const connectionError = new Error("Could not connect to the Backend. Check that it is running and try again.");
        connectionError.code = "BACKEND_UNREACHABLE";
        throw connectionError;
      }
      throw error;
    } finally {
      clearTimeout(timeout);
      options.signal?.removeEventListener("abort", abort);
    }
  }

  async refreshSession() {
    if (this.refreshPromise) return this.refreshPromise;
    const refreshToken = storage.get("refreshToken");
    if (!refreshToken) throw Object.assign(new Error("Please sign in again."), { status: 401 });
    const refresh = async () => {
      // Another tab may already have rotated the shared token while we waited.
      if (storage.get("refreshToken") !== refreshToken) return;
      try {
        const response = await this.post("/auth/refresh", { refreshToken });
        if (storage.get("refreshToken") !== refreshToken) return;
        const result = response?.data;
        if (response?.success !== true || !result?.token || !result.refreshToken
            || result.userId !== storage.get("authUserId")
            || result.loginType !== storage.get("authLoginType")
            || !Number.isFinite(Date.parse(result.expiresAt)) || Date.parse(result.expiresAt) <= Date.now()) {
          clearAuthSession();
          throw Object.assign(new Error("The refresh response is invalid. Please sign in again."), { status: 401 });
        }
        storage.set("accessToken", result.token);
        storage.set("refreshToken", result.refreshToken);
        invalidateSessionCache();
      } catch (error) {
        // This backend returns 401 for InvalidAuthTokenException; a generic 400 is validation, not proof of expiry.
        const invalidCredential = [401, 403].includes(error.status)
          || (error.status === 400 && ["INVALID_REFRESH_TOKEN", "REFRESH_TOKEN_EXPIRED", "REFRESH_TOKEN_REVOKED"].includes(error.code));
        if (invalidCredential && storage.get("refreshToken") === refreshToken) {
          clearAuthSession();
          error.status = 401;
        }
        throw error;
      }
    };
    const pending = globalThis.navigator?.locks
      ? navigator.locks.request("sos-auth-refresh", refresh) : refresh();
    this.refreshPromise = pending;
    try { await pending; }
    finally { if (this.refreshPromise === pending) this.refreshPromise = null; }
  }
}

export function clearAuthSession() {
  authGeneration++;
  invalidateSessionCache();
  for (const key of ["accessToken", "refreshToken", "authUserId", "authLoginType", "authSessionId"]) storage.remove(key);
  if (typeof window !== "undefined" && typeof window.dispatchEvent === "function") {
    window.dispatchEvent(new Event("sos:auth-cleared"));
  }
}

export const apiClient = new ApiClient();
export { ApiClient };
