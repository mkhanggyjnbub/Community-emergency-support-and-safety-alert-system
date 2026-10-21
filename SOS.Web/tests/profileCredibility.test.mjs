import test from "node:test";
import assert from "node:assert/strict";

const values = new Map([
  ["accessToken", "user-token"],
  ["authSessionId", "session-1"],
]);
globalThis.window = {
  location: new URL("http://localhost:5080/pages/profile/profile.html"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { credibilityService } = await import("../js/services/credibilityService.js");
const { violationBehaviorService } = await import("../js/services/violationBehaviorService.js");

function json(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

test("loads current credibility and paged history for the signed-in user", async () => {
  const requests = [];
  globalThis.fetch = async (url) => {
    requests.push(new URL(url));
    if (requests.length === 1) {
      return json({ success: true, data: { credibilityScore: 82, credibilityStatus: "good" } });
    }
    return json({ success: true, data: { pageNumber: 2, totalPages: 3, items: [] } });
  };

  assert.equal((await credibilityService.getCurrent()).credibilityScore, 82);
  assert.equal((await credibilityService.getHistory({ pageNumber: 2, pageSize: 10 })).pageNumber, 2);
  assert.equal(requests[0].pathname, "/api/credibility/current");
  assert.equal(requests[1].pathname, "/api/credibility/history");
  assert.equal(requests[1].searchParams.get("pageNumber"), "2");
});

test("submits a restore request for one credibility deduction", async () => {
  let captured;
  globalThis.fetch = async (url, options) => {
    captured = { url: new URL(url), options };
    return json({ success: true, data: { restoreRequestId: "restore-1", status: "pending" } }, 201);
  };

  const result = await credibilityService.requestRestore("history-1", "Điểm bị trừ chưa chính xác.");
  assert.equal(result.status, "pending");
  assert.equal(captured.url.pathname, "/api/credibility/restore-requests");
  assert.equal(captured.options.method, "POST");
  assert.deepEqual(JSON.parse(captured.options.body), {
    credibilityHistoryId: "history-1",
    requestContent: "Điểm bị trừ chưa chính xác.",
  });
});

test("administrator reads and updates a user's score through the credibility API", async () => {
  const requests = [];
  globalThis.fetch = async (url, options = {}) => {
    requests.push({ url: new URL(url), options });
    return json({ success: true, data: { credibilityScore: 74, credibilityStatus: "good" } });
  };

  const current = await credibilityService.getCurrent("user-1");
  const updated = await credibilityService.updatePoints({
    targetUserId: "user-1",
    pointDelta: -6,
    reason: "  Confirmed community violation.  ",
  });

  assert.equal(current.credibilityScore, 74);
  assert.equal(updated.credibilityScore, 74);
  assert.equal(requests[0].url.pathname, "/api/credibility/current");
  assert.equal(requests[0].url.searchParams.get("targetUserId"), "user-1");
  assert.equal(requests[1].url.pathname, "/api/credibility/update");
  assert.equal(requests[1].options.method, "POST");
  assert.deepEqual(JSON.parse(requests[1].options.body), {
    targetUserId: "user-1",
    pointDelta: -6,
    reason: "Confirmed community violation.",
  });
});

test("loads active violation behaviors for the profile", async () => {
  let requestedUrl;
  globalThis.fetch = async (url) => {
    requestedUrl = new URL(url);
    return json({
      success: true,
      data: {
        items: [{ behaviorId: "behavior-1", behaviorName: "Báo SOS giả", severity: "high" }],
      },
    });
  };

  const items = await violationBehaviorService.listActive();
  assert.equal(items.length, 1);
  assert.equal(requestedUrl.pathname, "/api/violation-behaviors");
  assert.equal(requestedUrl.searchParams.get("isActive"), "true");
});
