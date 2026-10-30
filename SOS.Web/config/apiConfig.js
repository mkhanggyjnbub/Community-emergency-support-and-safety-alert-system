if (typeof document !== "undefined") {
  try {
    await import("./runtimeConfig.local.js");
  } catch (error) {
    // The ignored local override is optional; surface syntax/runtime errors in a file that exists.
    if (!(error instanceof TypeError)) throw error;
  }
}

const apiBaseUrl = (globalThis.APP_CONFIG?.apiBaseUrl || "http://localhost:5080")
  .replace(/\/+$/, "");
export const API_URL = `${apiBaseUrl}/api`;
export const SIGNALR_HUB_URL = `${apiBaseUrl}/hubs/safety-alerts`;

// Public Web OAuth audience shared with Mobile and SOS.API; not a client secret.
const defaultGoogleClientId = "461970230588-ge9to4uqs3fjhve0dposoi5j004v1djh.apps.googleusercontent.com";

export function getGoogleClientId() {
  // An omitted/blank local setting must not hide sign-in on fresh checkouts.
  return globalThis.APP_CONFIG?.googleClientId?.trim() || defaultGoogleClientId;
}

export const API_CONFIG = Object.freeze({
  baseUrl: API_URL,
  signalRHubUrl: SIGNALR_HUB_URL,
  signalRClientUrl: new URL("../js/vendor/signalr.min.js", import.meta.url).href,
  timeoutMs: 15000,
});
