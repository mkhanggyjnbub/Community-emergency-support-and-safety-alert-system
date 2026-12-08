import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "loads current credibility and history for the selected account": "[UT537-01] CurrentCredibilityAndHistory_LoadsCurrentCredibilityAndHistoryForTheSelectedAccount_LoadsCurrentCredibilityAndHistoryForTheSelectedAccount",
  "administrator loads computed access for the selected account": "[UT540-01] GetAccess_AdministratorLoadsComputedAccessForTheSelectedAccount_AdministratorLoadsComputedAccessForTheSelectedAccount",
  "updates credibility with an audited point delta and reason": "[UT543-01] UpdateCredibilityPoint_CredibilityWithAnAuditedPointDeltaAndReason_UpdatesCredibilityWithAnAuditedPointDeltaAndReason",
  "lists restore requests for the selected account and status": "[UT539-01] FetchRestoreRequests_ListsRestoreRequestsForTheSelectedAccountAndStatus_ListsRestoreRequestsForTheSelectedAccountAndStatus",
  "reviews a pending restore request with the administrator token": "[UT542-01] ReviewRestoreRequest_ReviewsAPendingRestoreRequestWithTheAdministratorToken_ReviewsAPendingRestoreRequestWithTheAdministratorToken",
  "rejects invalid credibility list contracts": "[UT539-02] FetchRestoreRequests_InvalidCredibilityListContracts_RejectsInvalidCredibilityListContracts"
};

import { test } from "vitest";
import assert from "node:assert/strict";

const values = new Map([["accessToken", "admin-token"]]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { credibilityService } = await import("../js/services/credibilityService.js");

function json(body, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

test(reportCaseTitle("loads current credibility and history for the selected account", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push({ url, options });
    if (new URL(url).pathname.endsWith("/current")) {
      return json({ success: true, data: { userId: "user-1", credibilityScore: 80 } });
    }
    return json({ success: true, data: { pageNumber: 1, totalPages: 1, items: [] } });
  };

  const current = await credibilityService.fetchCurrentCredibility("user-1");
  const history = await credibilityService.fetchCredibilityHistory({
    targetUserId: "user-1",
    pageNumber: 1,
    pageSize: 10,
  });

  assert.equal(requests[0].url, "http://localhost:5080/api/credibility/current?targetUserId=user-1");
  assert.equal(new URL(requests[1].url).pathname, "/api/credibility/history");
  assert.equal(requests[0].options.headers.Authorization, "Bearer admin-token");
  assert.equal(current.credibilityScore, 80);
  assert.deepEqual(history.items, []);
});

test(reportCaseTitle("administrator loads computed access for the selected account", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url: new URL(url), options };
    return json({
      success: true,
      data: { score: 49, level: "Restricted", requiredScoreForFullAccess: 90, features: [] },
    });
  };

  const result = await credibilityService.getAccess("user/1", "admin-token");

  assert.equal(request.url.pathname, "/api/credibility/users/user%2F1/access");
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
  assert.equal(result.level, "Restricted");
});

test(reportCaseTitle("updates credibility with an audited point delta and reason", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return json({ success: true, data: { userId: "user-1", credibilityScore: 85 } });
  };

  const result = await credibilityService.updateCredibilityPoint({
    targetUserId: "user-1",
    pointDelta: 5,
    reason: "Resolved appeal",
    idempotencyKey: "request-1",
  });

  assert.equal(request.url, "http://localhost:5080/api/credibility/update");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), {
    targetUserId: "user-1",
    pointDelta: 5,
    reason: "Resolved appeal",
    idempotencyKey: "request-1",
  });
  assert.equal(result.credibilityScore, 85);
});

test(reportCaseTitle("lists restore requests for the selected account and status", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return json({ success: true, data: { pageNumber: 2, totalPages: 3, items: [] } });
  };

  await credibilityService.fetchRestoreRequests({
    targetUserId: "user-1",
    status: "pending",
    pageNumber: 2,
    pageSize: 10,
  });

  const url = new URL(request.url);
  assert.equal(url.pathname, "/api/credibility/restore-requests");
  assert.equal(url.searchParams.get("targetUserId"), "user-1");
  assert.equal(url.searchParams.get("status"), "pending");
  assert.equal(url.searchParams.get("pageNumber"), "2");
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
});

test(reportCaseTitle("reviews a pending restore request with the administrator token", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return json({
      success: true,
      data: { restoreRequestId: "request/1", status: "approved", restoredPoints: 10 },
    });
  };

  const result = await credibilityService.reviewRestoreRequest("request/1", {
    decision: "approved",
    reviewNote: "The deduction was incorrect.",
    restoredPoints: 10,
  });

  assert.equal(
    request.url,
    "http://localhost:5080/api/credibility/restore-requests/request%2F1/review",
  );
  assert.equal(request.options.method, "POST");
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
  assert.deepEqual(JSON.parse(request.options.body), {
    decision: "approved",
    reviewNote: "The deduction was incorrect.",
    restoredPoints: 10,
  });
  assert.equal(result.status, "approved");
});

test(reportCaseTitle("rejects invalid credibility list contracts", reportTitles), async () => {
  globalThis.fetch = async () => json({ success: true, data: { items: null } });
  await assert.rejects(
    credibilityService.fetchRestoreRequests(),
    /Unexpected credibility restore request list response/,
  );
});
