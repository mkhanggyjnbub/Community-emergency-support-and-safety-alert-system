import { API_CONFIG } from "../../config/apiConfig.js";
import { authSession } from "../utils/authSession.js";
import { storage } from "../utils/storage.js";

export class ApiError extends Error {
  constructor(message, status, errors = []) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.errors = errors;
  }
}

class ApiClient {
  constructor(baseUrl = API_CONFIG.baseUrl) {
    this.baseUrl = baseUrl;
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

  async request(path, { body, headers = {}, ...options } = {}) {
    const token = storage.get("accessToken");
    const controller = new AbortController();
    const timeout = window.setTimeout(() => controller.abort(), API_CONFIG.timeoutMs);
    let response;
    try {
      response = await fetch(`${this.baseUrl}${path}`, {
        ...options,
        signal: controller.signal,
        headers: {
          Accept: "application/json",
          ...(body === undefined ? {} : { "Content-Type": "application/json" }),
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
          ...headers,
        },
        body: body === undefined ? undefined : JSON.stringify(body),
      });
    } catch (error) {
      if (error?.name === "AbortError") {
        throw new ApiError("The request timed out. Please try again.", 0);
      }
      throw new ApiError("Unable to connect to the server.", 0);
    } finally {
      window.clearTimeout(timeout);
    }

    if (!response.ok) {
      let payload = null;
      try {
        payload = await response.json();
      } catch {
        // The server may return an empty or non-JSON error response.
      }
      if (response.status === 401 && token) authSession.clear();
      const errors = payload?.errors && !Array.isArray(payload.errors)
        ? Object.values(payload.errors).flat()
        : payload?.errors ?? [];
      throw new ApiError(
        payload?.message
          ?? errors[0]
          ?? payload?.title
          ?? `API request failed with status ${response.status}.`,
        response.status,
        errors,
      );
    }

    if (response.status === 204) return null;
    const responseText = await response.text();
    return responseText ? JSON.parse(responseText) : null;
  }
}

export const apiClient = new ApiClient();
export { ApiClient };
