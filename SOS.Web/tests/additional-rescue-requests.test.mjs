import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "Dispatcher lists additional rescue requests through the dedicated endpoint": "[UT575-01] AdditionalRescueRequestEndpoint_DispatcherListsAdditionalRescueRequestsThroughTheDedicatedEndpoint_DispatcherListsAdditionalRescueRequestsThroughTheDedicatedEndpoint"
};

import { test } from "vitest";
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

test(reportCaseTitle("Dispatcher lists additional rescue requests through the dedicated endpoint", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify([{
      additionalRescueRequestId: "additional-1",
      sosRequestId: "sos-1",
      requestingSupporterName: "Supporter An",
      requestedSupporterCount: 2,
      acceptedSupporterCount: 1,
    }]), { status: 200, headers: { "Content-Type": "application/json" } });
  };

  const result = await sosService.listAdditionalRescueRequests();

  assert.equal(result.length, 1);
  assert.equal(request.url, "http://localhost:5080/api/dispatcher/rescue-requests/additional-requests");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer dispatcher-token");
});

test(reportCaseTitle("View Additional Rescue Request has a separate Dispatcher screen", reportTitles), async () => {
  const html = await readFile(new URL("../pages/rescue/additional-rescue-requests.html", import.meta.url), "utf8");
  const page = await readFile(new URL("../js/pages/additionalRescueRequestsPage.js", import.meta.url), "utf8");
  const app = await readFile(new URL("../js/app.js", import.meta.url), "utf8");

  assert.match(html, /data-feature="additional-rescue-requests"/);
  assert.match(html, /<h1>View Additional Rescue Request<\/h1>/);
  assert.match(html, /data-additional-list/);
  assert.match(page, /listAdditionalRescueRequests/);
  assert.match(page, /Open Rescue Request/);
  assert.match(app, /mountAdditionalRescueRequestsPage/);
  assert.match(app, /session\?\.role !== "Dispatcher"/);
});
