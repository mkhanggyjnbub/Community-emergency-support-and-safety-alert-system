import test from "node:test";
import assert from "node:assert/strict";

for (const hostname of ["localhost", "127.0.0.1"]) {
  test(`API and SignalR default to localhost from frontend hostname ${hostname}`, async () => {
    globalThis.window = { location: new URL(`http://${hostname}:3000/`) };
    const { API_URL, SIGNALR_HUB_URL } = await import(`../config/apiConfig.js?host=${hostname}`);
    assert.equal(API_URL, "http://localhost:5080/api");
    assert.equal(SIGNALR_HUB_URL, "http://localhost:5080/hubs/safety-alerts");
  });
}

test("API and SignalR share the runtime override", async () => {
  globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test/" };
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?override=1");
  assert.equal(API_URL, "https://api.example.test/api");
  assert.equal(SIGNALR_HUB_URL, "https://api.example.test/hubs/safety-alerts");
  delete globalThis.APP_CONFIG;
});
