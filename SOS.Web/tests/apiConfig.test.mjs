import { afterEach, test, vi } from "vitest";
import assert from "node:assert/strict";

afterEach(() => {
  delete globalThis.APP_CONFIG;
  vi.resetModules();
});

test("API and SignalR use the configured localhost default", async () => {
  delete globalThis.APP_CONFIG;
  vi.resetModules();
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?default-config");
  assert.equal(API_URL, "http://localhost:5080/api");
  assert.equal(SIGNALR_HUB_URL, "http://localhost:5080/hubs/safety-alerts");
});

test("API and SignalR share the runtime override", async () => {
  globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test/" };
  vi.resetModules();
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?runtime-override");
  assert.equal(API_URL, "https://api.example.test/api");
  assert.equal(SIGNALR_HUB_URL, "https://api.example.test/hubs/safety-alerts");
});
