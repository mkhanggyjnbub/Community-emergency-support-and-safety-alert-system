const apiOrigin = `${window.location.protocol === "https:" ? "https:" : "http:"}//${window.location.hostname || "localhost"}:5080`;
export const API_URL = `${apiOrigin}/api`;
export const SIGNALR_HUB_URL = `${apiOrigin}/hubs/safety-alerts`;

export const API_CONFIG = Object.freeze({
  baseUrl: API_URL,
  signalRHubUrl: SIGNALR_HUB_URL,
  timeoutMs: 15000,
});
