import test from "node:test";
import assert from "node:assert/strict";

for (const hostname of ["localhost", "127.0.0.1", "192.168.1.109"]) {
  test(`API and SignalR use the frontend hostname ${hostname}`, async () => {
    globalThis.window = { location: new URL(`http://${hostname}:3000/`) };
    const { API_URL, SIGNALR_HUB_URL } = await import(`../config/apiConfig.js?host=${hostname}`);
    assert.equal(API_URL, `http://${hostname}:5080/api`);
    assert.equal(SIGNALR_HUB_URL, `http://${hostname}:5080/hubs/safety-alerts`);
  });
}
