import { afterEach, test, vi } from "vitest";
import assert from "node:assert/strict";

afterEach(() => {
  delete globalThis.APP_CONFIG;
  vi.unstubAllEnvs();
  vi.resetModules();
});

test("API and SignalR use the build environment backend origin", async () => {
  vi.stubEnv("VITE_API_BASE_URL", "https://sos-api-4v5z.onrender.com/");
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?build-environment");
  assert.equal(API_URL, "https://sos-api-4v5z.onrender.com/api");
  assert.equal(SIGNALR_HUB_URL, "https://sos-api-4v5z.onrender.com/hubs/safety-alerts");
});

test("local runtime configuration can override the build environment", async () => {
  vi.stubEnv("VITE_API_BASE_URL", "https://sos-api-4v5z.onrender.com");
  globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test/" };
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?runtime-over-build");
  assert.equal(API_URL, "https://api.example.test/api");
  assert.equal(SIGNALR_HUB_URL, "https://api.example.test/hubs/safety-alerts");
});

test("API and SignalR use the configured localhost default", async () => {
  delete globalThis.APP_CONFIG;
  vi.resetModules();
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?default-config");
  assert.equal(API_URL, "http://localhost:5080/api");
  assert.equal(SIGNALR_HUB_URL, "http://localhost:5080/hubs/safety-alerts");
  const { getGoogleClientId } = await import("../config/apiConfig.js?default-config");
  assert.equal(getGoogleClientId(), "461970230588-ge9to4uqs3fjhve0dposoi5j004v1djh.apps.googleusercontent.com");
});

test("Google Web client defaults survive blank local settings and allow overrides", async () => {
  const { getGoogleClientId } = await import("../config/apiConfig.js?google-overrides");
  for (const googleClientId of [undefined, "", "   "]) {
    globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test", googleClientId };
    assert.equal(getGoogleClientId(), "461970230588-ge9to4uqs3fjhve0dposoi5j004v1djh.apps.googleusercontent.com");
  }
  globalThis.APP_CONFIG = { googleClientId: "  another-web-client  " };
  assert.equal(getGoogleClientId(), "another-web-client");
});

test("API and SignalR share the runtime override", async () => {
  globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test/" };
  vi.resetModules();
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?runtime-override");
  assert.equal(API_URL, "https://api.example.test/api");
  assert.equal(SIGNALR_HUB_URL, "https://api.example.test/hubs/safety-alerts");
});
