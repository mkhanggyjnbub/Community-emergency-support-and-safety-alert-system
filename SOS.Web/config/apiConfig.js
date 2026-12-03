// Static production builds replace DEV with false, including when previewed locally.
const useLocalRuntimeConfig = import.meta.env?.DEV ?? true;
if (useLocalRuntimeConfig && typeof document !== "undefined") {
  try {
    const localRuntimeConfig = "./runtimeConfig.local.js";
    await import(/* @vite-ignore */ localRuntimeConfig);
  } catch (error) {
    // The ignored local override is optional; surface syntax/runtime errors in a file that exists.
    const missingOptionalOverride = error instanceof TypeError
      || String(error?.message || "").includes("runtimeConfig.local.js");
    if (!missingOptionalOverride) throw error;
  }
}

const apiBaseUrl = (
  globalThis.APP_CONFIG?.apiBaseUrl
  || import.meta.env?.VITE_API_BASE_URL
  || "http://localhost:5080"
)
  .replace(/\/+$/, "");
export const API_URL = `${apiBaseUrl}/api`;
export const SIGNALR_HUB_URL = `${apiBaseUrl}/hubs/safety-alerts`;

// Public Web OAuth audience shared with Mobile and SOS.API; not a client secret.
const defaultGoogleClientId = "298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com";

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
