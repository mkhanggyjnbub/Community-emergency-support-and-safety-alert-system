import { API_CONFIG } from "../../config/apiConfig.js";
import { storage } from "../utils/storage.js";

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

  async getBlob(path, { headers = {}, ...options } = {}) {
    const token = storage.get("accessToken");
    const response = await fetch(`${this.baseUrl}${path}`, {
      ...options,
      method: "GET",
      headers: {
        Accept: "application/octet-stream",
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...headers,
      },
    });

    if (!response.ok) throw await createApiError(response);
    return response.blob();
  }

  async request(path, { body, headers = {}, ...options } = {}) {
    const token = storage.get("accessToken");
    const isForm = typeof FormData !== "undefined" && body instanceof FormData;
    const response = await fetch(`${this.baseUrl}${path}`, {
      ...options,
      headers: {
        Accept: "application/json",
        ...(body === undefined || isForm ? {} : { "Content-Type": "application/json" }),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...headers,
      },
      body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
    });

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
