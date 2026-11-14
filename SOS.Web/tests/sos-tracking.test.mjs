import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([
  ["accessToken", "dispatcher-token"],
  ["authSessionId", "dispatcher-session"],
]);
globalThis.window = {
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { sosService } = await import("../js/services/sosService.js");

test("dispatcher tracking uses the protected SOS tracking endpoint", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      sosRequestId: "sos-1",
      requesterName: "Nguyen An",
      supporters: [],
      additionalRescueRequests: [],
    }), { status: 200, headers: { "Content-Type": "application/json" } });
  };

  const result = await sosService.getTracking("sos-1");

  assert.equal(request.url, "http://localhost:5080/api/sosrequest/sos-1/tracking");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer dispatcher-token");
  assert.equal(result.requesterName, "Nguyen An");
});

test("Monitor Rescue Requests exposes an active queue and read-only tracking detail", async () => {
  const html = await readFile(new URL("../pages/sos/sos-monitoring.html", import.meta.url), "utf8");
  const page = await readFile(new URL("../js/pages/sosMonitoringPage.js", import.meta.url), "utf8");
  const app = await readFile(new URL("../js/app.js", import.meta.url), "utf8");

  assert.match(html, /data-feature="sos-monitoring"/);
  assert.match(html, /data-sos-list/);
  assert.match(html, /data-sos-detail/);
  assert.match(html, /<h1>Monitor Rescue Requests<\/h1>/);
  assert.match(page, /services\.listActiveRequests\(\)/);
  assert.match(page, /services\.getTracking\(selectedId\)/);
  assert.match(page, /sos:rescue-status-changed/);
  assert.match(page, /sos:location-updated/);
  assert.match(page, /Primary support/);
  assert.match(page, /Reinforcement/);
  assert.match(page, /additionalRescueRequestId/);
  assert.match(page, /acceptedSupporterCount/);
  assert.doesNotMatch(page, /innerHTML/);
  assert.match(app, /session\?\.role !== "Dispatcher"/);
  assert.match(app, /mountSosMonitoringPage/);
});
