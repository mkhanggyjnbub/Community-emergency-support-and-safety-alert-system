import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([
  ["accessToken", "test-token"],
  ["authSessionId", "test-session"],
]);
globalThis.window = {
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { rescueService } = await import("../js/services/rescueService.js");

test("current rescue requests use the supporter rescue endpoint", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify([
      { sosRequestId: "sos-1", sosStatus: "pending" },
      { sosRequestId: "sos-closed", sosStatus: "resolved" },
    ]), {
      status: 200,
      headers: { "Content-Type": "application/json" },
    });
  };

  const result = await rescueService.listRescues();

  assert.equal(result.length, 1);
  assert.equal(result[0].sosRequestId, "sos-1");
  assert.equal(request.url, "http://localhost:5080/api/rescue");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer test-token");
});

test("rescue history sends pagination and normalizes its response", async () => {
  let requestedUrl;
  globalThis.fetch = async (url) => {
    requestedUrl = url;
    return new Response(JSON.stringify({ items: [], totalCount: 25, page: 2, pageSize: 20, totalPages: 2 }), { status: 200 });
  };

  const result = await rescueService.getHistory(2, 20);

  assert.equal(requestedUrl, "http://localhost:5080/api/rescue/history?page=2&pageSize=20");
  assert.deepEqual(result, { items: [], totalCount: 25, page: 2, pageSize: 20, totalPages: 2 });
});

test("accepting support posts to the SOS accept endpoint", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      rescueRequestId: "rescue-1",
      sosRequestId: "sos-1",
      status: "accepted",
      respondedAt: "2026-11-05T10:00:00Z",
    }), { status: 200 });
  };

  const result = await rescueService.acceptRescue("sos-1");

  assert.equal(request.url, "http://localhost:5080/api/rescue/sos-1/accept");
  assert.equal(request.options.method, "POST");
  assert.equal(result.status, "accepted");
});

test("protected rescue details use the assignment-scoped endpoint", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      rescueRequestId: "rescue-1",
      sosRequestId: "sos-1",
      requesterName: "Nguyen An",
    }), { status: 200, headers: { "Content-Type": "application/json" } });
  };

  const result = await rescueService.getDetail("rescue-1");

  assert.equal(request.url, "http://localhost:5080/api/rescue/rescue-1");
  assert.equal(request.options.method, "GET");
  assert.equal(result.requesterName, "Nguyen An");
});

test("rescue page exposes mode, current requests, and accepted history controls", async () => {
  const html = await readFile(new URL("../pages/rescue/rescue-management.html", import.meta.url), "utf8");
  const page = await readFile(new URL("../js/pages/rescueManagementPage.js", import.meta.url), "utf8");
  const app = await readFile(new URL("../js/app.js", import.meta.url), "utf8");

  assert.match(html, /data-rescue-mode-toggle/);
  assert.match(html, /data-rescue-panel="requests"/);
  assert.match(html, /data-rescue-panel="history"/);
  assert.match(page, /rescues\.listRescues\(\)/);
  assert.match(page, /rescues\.acceptRescue\(item\.sosRequestId\)/);
  assert.match(page, /rescues\.getDetail\(accepted\.rescueRequestId\)/);
  assert.match(page, /Identity and exact location unlock after you accept/);
  assert.match(page, /rescues\.getHistory\(nextPage, HISTORY_PAGE_SIZE\)/);
  assert.match(page, /sos:notification-received/);
  assert.match(page, /sos:sos-updated/);
  assert.match(page, /sos:rescue-status-changed/);
  assert.doesNotMatch(page, /setInterval/);
  assert.match(app, /onSosUpdated/);
  assert.match(app, /onRescueStatusChanged/);
  assert.doesNotMatch(page, /innerHTML/);
});
