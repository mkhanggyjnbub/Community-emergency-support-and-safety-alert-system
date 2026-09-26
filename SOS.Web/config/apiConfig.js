export const API_URL = "http://localhost:5080/api";
export const SIGNALR_HUB_URL = "http://localhost:5080/hubs/safety-alerts";

export const API_CONFIG = Object.freeze({
  baseUrl: API_URL,
  signalRHubUrl: SIGNALR_HUB_URL,
  timeoutMs: 15000,
});
