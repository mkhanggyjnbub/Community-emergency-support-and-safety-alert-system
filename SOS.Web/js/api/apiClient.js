import { API_CONFIG } from "../../config/apiConfig.js";
import { storage } from "../utils/storage.js";

class ApiClient {
  constructor(baseUrl = API_CONFIG.baseUrl, timeoutMs = API_CONFIG.timeoutMs) {
    this.baseUrl = baseUrl;
    this.timeoutMs = timeoutMs;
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

  async getBlob(path, { headers = {}, signal, ...options } = {}) {
    const token = storage.get("accessToken");
    const controller = new AbortController();
    const abortFromCaller = () => controller.abort(signal?.reason);
    if (signal?.aborted) abortFromCaller();
    else signal?.addEventListener("abort", abortFromCaller, { once: true });
    const timeoutId = setTimeout(
      () => controller.abort(new DOMException("Request timed out.", "TimeoutError")),
      this.timeoutMs,
    );

    let response;
    try {
      response = await fetch(`${this.baseUrl}${path}`, {
        ...options,
        method: "GET",
        signal: controller.signal,
        headers: {
          Accept: "application/octet-stream",
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
          ...headers,
        },
      });
    } finally {
      clearTimeout(timeoutId);
      signal?.removeEventListener("abort", abortFromCaller);
    }

    if (!response.ok) throw await createApiError(response);
    return response.blob();
  }

  async request(path, { body, headers = {}, signal, ...options } = {}) {
    const token = storage.get("accessToken");
    const isFormData = typeof FormData !== "undefined" && body instanceof FormData;
    const controller = new AbortController();
    const abortFromCaller = () => controller.abort(signal?.reason);
    if (signal?.aborted) abortFromCaller();
    else signal?.addEventListener("abort", abortFromCaller, { once: true });
    const timeoutId = setTimeout(
      () => controller.abort(new DOMException("Request timed out.", "TimeoutError")),
      this.timeoutMs,
    );

    let response;
    try {
      response = await fetch(`${this.baseUrl}${path}`, {
        ...options,
        signal: controller.signal,
        headers: {
          Accept: "application/json",
          ...(body === undefined || isFormData ? {} : { "Content-Type": "application/json" }),
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
          ...headers,
        },
        body: body === undefined ? undefined : isFormData ? body : JSON.stringify(body),
      });
    } finally {
      clearTimeout(timeoutId);
      signal?.removeEventListener("abort", abortFromCaller);
    }
    if (!response.ok) throw await createApiError(response);

    if (response.status === 204) return null;
    const responseText = await response.text();
    return responseText ? JSON.parse(responseText) : null;
  }
}

async function createApiError(response) {
  let message = `API request failed with status ${response.status}.`;
  try {
    const errorBody = await response.json();
    message = errorBody?.message || errorBody?.errors?.[0] || message;
  } catch {
    // Keep the HTTP status message for non-JSON responses.
  }
  const error = new Error(message);
  error.status = response.status;
  return error;
}

export const apiClient = new ApiClient();
export { ApiClient };
