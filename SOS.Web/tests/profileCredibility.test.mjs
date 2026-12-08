import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "loads current credibility and paged history for the signed-in user": "[UT538-01] ReadCurrentScoreAndHistory_LoadsCurrentCredibilityAndPagedHistoryForTheSignedInUser_LoadsCurrentCredibilityAndPagedHistoryForTheSignedInUser",
  "loads the current user's computed feature access status": "[UT540-02] GetAccess_LoadsTheCurrentUserSComputedFeatureAccessStatus_LoadsTheCurrentUserSComputedFeatureAccessStatus",
  "submits a restore request for one credibility deduction": "[UT541-01] RequestRestore_SubmitsARestoreRequestForOneCredibilityDeduction_SubmitsARestoreRequestForOneCredibilityDeduction",
  "UT093-01 administrator updates a user's score with a trimmed audit reason": "[UT093-01] UpdatePoints_AUserSScoreWithATrimmedAuditReason_UpdatesAUserSScoreWithATrimmedAuditReason",
  "UT093-02 updatePoints rejects a missing target user before the API call": "[UT093-02] UpdatePoints_AMissingTargetUserBeforeTheAPICall_RejectsAMissingTargetUserBeforeTheAPICall",
  "UT093-03 updatePoints rejects a zero point change before the API call": "[UT093-03] UpdatePoints_AZeroPointChangeBeforeTheAPICall_RejectsAZeroPointChangeBeforeTheAPICall",
  "UT093-04 updatePoints rejects a fractional point change before the API call": "[UT093-04] UpdatePoints_AFractionalPointChangeBeforeTheAPICall_RejectsAFractionalPointChangeBeforeTheAPICall",
  "UT093-05 updatePoints rejects a non-numeric point change before the API call": "[UT093-05] UpdatePoints_ANonNumericPointChangeBeforeTheAPICall_RejectsANonNumericPointChangeBeforeTheAPICall",
  "UT093-06 updatePoints rejects a blank reason before the API call": "[UT093-06] UpdatePoints_ABlankReasonBeforeTheAPICall_RejectsABlankReasonBeforeTheAPICall",
  "UT093-07 updatePoints rejects an unsuccessful API envelope": "[UT093-07] UpdatePoints_AnUnsuccessfulAPIEnvelope_RejectsAnUnsuccessfulAPIEnvelope",
  "UT093-08 updatePoints propagates an API rejection unchanged": "[UT093-08] UpdatePoints_UpdatePointsPropagatesAnAPIRejectionUnchanged_UT09308UpdatePointsPropagatesAnAPIRejectionUnchanged",
  "loads active violation behaviors for the profile": "[UT588-01] ListActive_LoadsActiveViolationBehaviorsForTheProfile_LoadsActiveViolationBehaviorsForTheProfile"
};

import { afterEach, test, vi } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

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
const { credibilityApi } = await import("../js/api/credibilityApi.js");
const { violationBehaviorService } = await import("../js/services/violationBehaviorService.js");
const { formatCredibilityHistoryReason, restoreStatus } = await import("../js/pages/profileCredibilityPage.js");

afterEach(() => vi.restoreAllMocks());

function json(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

test(reportCaseTitle("hides the technical restore request id from legacy history reasons", reportTitles), () => {
  assert.equal(
    formatCredibilityHistoryReason(
      "Credibility restored after request 76adb3e0-55a0-4cd6-8b03-335f5a49789b: okkk bạn",
    ),
    "Credibility points restored: okkk bạn",
  );
  assert.equal(formatCredibilityHistoryReason("mmm"), "mmm");
});

test(reportCaseTitle("blocks duplicate restore requests while pending or after approval", reportTitles), () => {
  assert.deepEqual(
    restoreStatus({ restoreRequestStatus: "pending" }),
    { status: "pending", label: "Pending review", blocksRequest: true },
  );
  assert.deepEqual(
    restoreStatus({ restoreRequestStatus: "approved", restoredPoints: 3 }),
    { status: "approved", label: "Restored +3", blocksRequest: true },
  );
  assert.deepEqual(
    restoreStatus({ restoreRequestStatus: "rejected" }),
    { status: "rejected", label: "Rejected", blocksRequest: false },
  );
});

test(reportCaseTitle("loads current credibility and paged history for the signed-in user", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url) => {
    requests.push(new URL(url));
    if (requests.length === 1) {
      return json({ success: true, data: { credibilityScore: 82, credibilityStatus: "good" } });
    }
    return json({
      success: true,
      data: {
        pageNumber: 2,
        totalPages: 3,
        items: [{
          historyId: "history-1",
          pointDelta: -10,
          restoreRequestStatus: "approved",
          restoredPoints: 10,
        }],
      },
    });
  };

  assert.equal((await credibilityService.getCurrent()).credibilityScore, 82);
  const history = await credibilityService.getHistory({ pageNumber: 2, pageSize: 10 });
  assert.equal(history.pageNumber, 2);
  assert.equal(history.items[0].restoreRequestStatus, "approved");
  assert.equal(history.items[0].restoredPoints, 10);
  assert.equal(requests[0].pathname, "/api/credibility/current");
  assert.equal(requests[1].pathname, "/api/credibility/history");
  assert.equal(requests[1].searchParams.get("pageNumber"), "2");
});

test(reportCaseTitle("loads the current user's computed feature access status", reportTitles), async () => {
  let requestUrl;
  globalThis.fetch = async (url) => {
    requestUrl = new URL(url);
    return json({
      success: true,
      data: {
        score: 35,
        level: "Restricted",
        requiredScoreForFullAccess: 90,
        features: [{
          featureCode: "COMMENT_CREATE",
          accessMode: "Deny",
          isAllowed: false,
          requiredScore: 50,
          message: "This feature requires a credibility score of at least 50.",
        }],
      },
    });
  };

  const access = await credibilityService.getAccess();

  assert.equal(requestUrl.pathname, "/api/credibility/access");
  assert.equal(access.score, 35);
  assert.equal(access.features[0].accessMode, "Deny");
});

test(reportCaseTitle("submits a restore request for one credibility deduction", reportTitles), async () => {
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

test(reportCaseTitle("UT093-01 administrator updates a user's score with a trimmed audit reason", reportTitles), async () => {
  const update = vi.spyOn(credibilityApi, "updatePoints").mockResolvedValue({
    success: true,
    data: { credibilityScore: 74, credibilityStatus: "good" },
  });
  const updated = await credibilityService.updatePoints({
    targetUserId: "user-1",
    pointDelta: -6,
    reason: "  Confirmed community violation.  ",
    idempotencyKey: "credibility-update-1",
  });

  assert.equal(updated.credibilityScore, 74);
  assert.deepEqual(update.mock.calls[0][0], {
    targetUserId: "user-1",
    pointDelta: -6,
    reason: "Confirmed community violation.",
    idempotencyKey: "credibility-update-1",
  });
});

test(reportCaseTitle("UT093-02 updatePoints rejects a missing target user before the API call", reportTitles), async () => {
  const update = vi.spyOn(credibilityApi, "updatePoints");
  await assert.rejects(
    credibilityService.updatePoints({ targetUserId: "", pointDelta: 1, reason: "Valid reason" }),
    error => error.message === "Target user is required.",
  );
  assert.equal(update.mock.calls.length, 0);
});

test(reportCaseTitle("UT093-03 updatePoints rejects a zero point change before the API call", reportTitles), async () => {
  const update = vi.spyOn(credibilityApi, "updatePoints");
  await assert.rejects(
    credibilityService.updatePoints({ targetUserId: "user-1", pointDelta: 0, reason: "Valid reason" }),
    error => error.message === "Point change must be a non-zero integer.",
  );
  assert.equal(update.mock.calls.length, 0);
});

test(reportCaseTitle("UT093-04 updatePoints rejects a fractional point change before the API call", reportTitles), async () => {
  const update = vi.spyOn(credibilityApi, "updatePoints");
  await assert.rejects(
    credibilityService.updatePoints({ targetUserId: "user-1", pointDelta: 1.5, reason: "Valid reason" }),
    error => error.message === "Point change must be a non-zero integer.",
  );
  assert.equal(update.mock.calls.length, 0);
});

test(reportCaseTitle("UT093-05 updatePoints rejects a non-numeric point change before the API call", reportTitles), async () => {
  const update = vi.spyOn(credibilityApi, "updatePoints");
  await assert.rejects(
    credibilityService.updatePoints({ targetUserId: "user-1", pointDelta: "1", reason: "Valid reason" }),
    error => error.message === "Point change must be a non-zero integer.",
  );
  assert.equal(update.mock.calls.length, 0);
});

test(reportCaseTitle("UT093-06 updatePoints rejects a blank reason before the API call", reportTitles), async () => {
  const update = vi.spyOn(credibilityApi, "updatePoints");
  await assert.rejects(
    credibilityService.updatePoints({ targetUserId: "user-1", pointDelta: -1, reason: "   " }),
    error => error.message === "Reason for changing credibility is required.",
  );
  assert.equal(update.mock.calls.length, 0);
});

test(reportCaseTitle("UT093-07 updatePoints rejects an unsuccessful API envelope", reportTitles), async () => {
  vi.spyOn(credibilityApi, "updatePoints").mockResolvedValue({ success: false, data: null });
  await assert.rejects(
    credibilityService.updatePoints({ targetUserId: "user-1", pointDelta: 1, reason: "Valid reason" }),
    error => error.message === "Unexpected response while updating credibility.",
  );
});

test(reportCaseTitle("UT093-08 updatePoints propagates an API rejection unchanged", reportTitles), async () => {
  const failure = Object.assign(new Error("Credibility API unavailable"), { status: 503 });
  vi.spyOn(credibilityApi, "updatePoints").mockRejectedValue(failure);
  await assert.rejects(
    credibilityService.updatePoints({ targetUserId: "user-1", pointDelta: 1, reason: "Valid reason" }),
    error => error === failure,
  );
});

test(reportCaseTitle("loads active violation behaviors for the profile", reportTitles), async () => {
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

  const items = await violationBehaviorService.listActive({ audience: "customer" });
  assert.equal(items.length, 1);
  assert.equal(requestedUrl.pathname, "/api/violation-behaviors");
  assert.equal(requestedUrl.searchParams.get("isActive"), "true");
  assert.equal(requestedUrl.searchParams.get("audience"), "customer");
});

test(reportCaseTitle("profile links open separate credibility and Support Point pages", reportTitles), async () => {
  const profile = await readFile(new URL("../pages/profile/profile.html", import.meta.url), "utf8");
  const credibilityPage = await readFile(new URL("../pages/profile/credibility_management.html", import.meta.url), "utf8");
  const supportPage = await readFile(new URL("../pages/profile/support_point_management.html", import.meta.url), "utf8");
  const navbar = await readFile(new URL("../components/layout/navbar.html", import.meta.url), "utf8");
  const summary = profile.slice(
    profile.indexOf('class="profile-sidebar"'),
    profile.indexOf('class="profile-main"'),
  );
  const screen = credibilityPage.slice(
    credibilityPage.indexOf('id="userCredibilityPanel"'),
    credibilityPage.indexOf('id="credibilityRestoreDialog"'),
  );

  assert.match(profile, /href="\.\/credibility_management\.html"/);
  assert.match(profile, /href="\.\/support_point_management\.html"/);
  assert.match(profile, /class="profile-info-action__arrow"/);
  assert.match(profile, /title="View credibility details"/);
  assert.match(profile, /title="View Support Points and performance"/);
  assert.match(summary, /id="avatarImage"[\s\S]*id="itemCredibilityScore"[\s\S]*id="itemSupportPoints"/);
  assert.doesNotMatch(summary, /Email|Phone/);
  assert.match(profile, /id="profileForm"[\s\S]*id="commonEmail"[\s\S]*id="contactPhone"/);
  assert.equal((screen.match(/role="tab"/g) ?? []).length, 6);
  assert.match(screen, /data-credibility-tab="currentCredibility">Current score</);
  assert.doesNotMatch(screen, /supporterPerformance|supportPointHistory|supportPointRestore/);
  assert.equal((screen.match(/data-violation-audience=/g) ?? []).length, 3);
  assert.equal((screen.match(/data-penalty-audience=/g) ?? []).length, 3);
  assert.match(screen, /data-violation-audience="general">General</);
  assert.match(screen, /data-penalty-audience="general">General</);
  for (const panelId of [
    "currentCredibility",
    "credibilityHistory",
    "credibilityAccessStatus",
    "violationBehaviors",
    "penalties",
    "credibilityRestoreRequests",
  ]) {
    assert.match(screen, new RegExp(`aria-controls="${panelId}"`));
    assert.match(screen, new RegExp(`id="${panelId}"[^>]*role="tabpanel"`));
  }
  assert.equal((screen.match(/data-point-history=/g) ?? []).length, 0);
  assert.equal((screen.match(/data-restore-type=/g) ?? []).length, 0);
  assert.match(screen, /id="credibilityRestoreOptionsPanel"/);
  assert.match(supportPage, /id="currentSupportPoints"/);
  assert.match(supportPage, /id="supportPointHistory"/);
  assert.match(supportPage, /id="supporterPerformance"/);
  assert.match(supportPage, /id="supportPointRestoreRequests"/);
  assert.equal((supportPage.match(/data-violation-audience=/g) ?? []).length, 3);
  assert.equal((supportPage.match(/data-penalty-audience=/g) ?? []).length, 3);
  assert.match(supportPage, /data-violation-audience="general">General</);
  assert.match(supportPage, /data-penalty-audience="general">General</);
  assert.doesNotMatch(screen, /Search|Filters|data-filter-form/);
  assert.doesNotMatch(navbar, /violation-behaviors\.html/);
});

test(reportCaseTitle("credibility pages do not interpolate API data into innerHTML", reportTitles), async () => {
  const pages = await Promise.all([
    "../pages/admin/credibility_admin.html",
    "../pages/dashboard/credibility.html",
    "../pages/dashboard/credibility_history.html",
    "../pages/profile/credibility_management.html",
    "../pages/profile/support_point_management.html",
  ].map((path) => readFile(new URL(path, import.meta.url), "utf8")));

  for (const page of pages) {
    assert.doesNotMatch(page, /innerHTML\s*=\s*(?:histories|data\.recentHistories)\.map/);
    assert.doesNotMatch(page, /innerHTML\s*=\s*`[^`]*\$\{err\.message/);
  }
});
