import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "current rescue requests use the supporter rescue endpoint": "[UT572-01] ListRescues_CurrentRescueRequestsUseTheSupporterRescueEndpoint_CurrentRescueRequestsUseTheSupporterRescueEndpoint",
  "pending Dispatcher assignments stay in the review queue instead of the general rescue list": "[UT572-02] ListRescues_PendingDispatcherAssignmentsStayInTheReviewQueueInsteadOfTheGeneralRescueList_PendingDispatcherAssignmentsStayInTheReviewQueueInsteadOfTheGeneralRescueList",
  "Supporter reviews and responds to Dispatcher assignments": "[UT579-01] ViewAndRespondToSupportAssignments_SupporterReviewsAndRespondsToDispatcherAssignments_SupporterReviewsAndRespondsToDispatcherAssignments",
  "rescue history sends pagination and normalizes its response": "[UT570-01] GetHistory_RescueHistorySendsPaginationAndNormalizesItsResponse_RescueHistorySendsPaginationAndNormalizesItsResponse",
  "accepting support posts to the SOS accept endpoint": "[UT566-01] AcceptRescue_Endpoint_AcceptEndpoint",
  "protected rescue details use the assignment-scoped endpoint": "[UT569-01] GetDetail_ProtectedRescueDetailsUseTheAssignmentScopedEndpoint_ProtectedRescueDetailsUseTheAssignmentScopedEndpoint",
  "cancelling an accepted rescue sends its required reason": "[UT567-02] CancelRescue_CancellingAnAcceptedRescueSendsItsRequiredReason_CancellingAnAcceptedRescueSendsItsRequiredReason",
  "cancelling a rescue requires a reason before making a request": "[UT567-01] CancelRescue_AReasonBeforeMakingARequest_RequiresAReasonBeforeMakingARequest",
  "requesting reinforcement sends a reason and requested supporter count": "[UT568-01] CreateAdditionalRequest_RequestingReinforcementSendsAReasonAndRequestedSupporterCount_RequestingReinforcementSendsAReasonAndRequestedSupporterCount",
  "submitting rescue completion sends image evidence as multipart form data": "[UT573-01] SubmitCompletion_SubmittingRescueCompletionSendsImageEvidenceAsMultipartFormData_SubmittingRescueCompletionSendsImageEvidenceAsMultipartFormData",
  "dispatcher reward queue and decisions use staff-scoped endpoints": "[UT571-03] GetPendingReviews_DispatcherRewardQueueAndDecisionsUseStaffScopedEndpoints_DispatcherRewardQueueAndDecisionsUseStaffScopedEndpoints",
  "dispatcher can record an approved pair-limit exception": "[UT571-01] GetPendingReviews_DispatcherCanRecordAnApprovedPairLimitException_DispatcherCanRecordAnApprovedPairLimitException",
  "dispatcher rejection requires a reason before making a request": "[UT571-02] GetPendingReviews_AReasonBeforeMakingARequest_RequiresAReasonBeforeMakingARequest"
};

import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([
  ["accessToken", "test-token"],
  ["authSessionId", "test-session"],
]);
globalThis.window = {
  addEventListener() {},
  removeEventListener() {},
  dispatchEvent() { return true; },
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { rescueService } = await import("../js/services/rescueService.js");
const { supportAssignmentService } = await import("../js/services/supportAssignmentService.js");

test(reportCaseTitle("current rescue requests use the supporter rescue endpoint", reportTitles), async () => {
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

test(reportCaseTitle("pending Dispatcher assignments stay in the review queue instead of the general rescue list", reportTitles), async () => {
  globalThis.fetch = async () => new Response(JSON.stringify([
    { sosRequestId: "sos-1", sosStatus: "active", rescueRequestId: "assignment-1", supportStatus: "pending" },
    { sosRequestId: "sos-2", sosStatus: "active", rescueRequestId: "rescue-2", supportStatus: "accepted" },
  ]), { status: 200 });

  const result = await rescueService.listRescues();

  assert.deepEqual(result.map((item) => item.sosRequestId), ["sos-2"]);
});

test(reportCaseTitle("Supporter reviews and responds to Dispatcher assignments", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push({ url, options });
    if (options.method === "GET") {
      return new Response(JSON.stringify({
        success: true,
        data: [{
          assignmentId: "assignment-1",
          sosRequestId: "sos-1",
          requesterName: "Requester",
          status: "pending",
          assignedAt: "2026-11-16T08:00:00Z",
        }],
      }), { status: 200 });
    }
    return new Response(JSON.stringify({
      success: true,
      data: { assignmentId: "assignment-1", status: "accepted" },
    }), { status: 200 });
  };

  const assignments = await supportAssignmentService.listPending();
  const response = await supportAssignmentService.respond("assignment-1", true);

  assert.equal(response.status, "accepted");
  assert.equal(requests[0].url, "http://localhost:5080/api/support-assignments/me");
  assert.equal(requests[1].url, "http://localhost:5080/api/support-assignments/assignment-1/respond");
  assert.deepEqual(JSON.parse(requests[1].options.body), { accept: true });
});

test(reportCaseTitle("rescue history sends pagination and normalizes its response", reportTitles), async () => {
  let requestedUrl;
  globalThis.fetch = async (url) => {
    requestedUrl = url;
    return new Response(JSON.stringify({ items: [], totalCount: 25, page: 2, pageSize: 20, totalPages: 2 }), { status: 200 });
  };

  const result = await rescueService.getHistory(2, 20);

  assert.equal(requestedUrl, "http://localhost:5080/api/rescue/history?page=2&pageSize=20");
  assert.deepEqual(result, { items: [], totalCount: 25, page: 2, pageSize: 20, totalPages: 2 });
});

test(reportCaseTitle("accepting support posts to the SOS accept endpoint", reportTitles), async () => {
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

test(reportCaseTitle("protected rescue details use the assignment-scoped endpoint", reportTitles), async () => {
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

test(reportCaseTitle("cancelling an accepted rescue sends its required reason", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      rescueRequestId: "rescue-1",
      sosRequestId: "sos-1",
      status: "cancelled",
      cancelReason: "Personal emergency",
      cancelledAt: "2026-11-14T08:00:00Z",
    }), { status: 200, headers: { "Content-Type": "application/json" } });
  };

  const result = await rescueService.cancelRescue("rescue-1", "  Personal emergency  ");

  assert.equal(request.url, "http://localhost:5080/api/rescue/rescue-1/cancel");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), { reason: "Personal emergency" });
  assert.equal(result.status, "cancelled");
});

test(reportCaseTitle("cancelling a rescue requires a reason before making a request", reportTitles), async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return new Response(); };

  await assert.rejects(
    rescueService.cancelRescue("rescue-1", "  "),
    /reason before cancelling/i,
  );
  assert.equal(called, false);
});

test(reportCaseTitle("requesting reinforcement sends a reason and requested supporter count", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      additionalRescueRequestId: "additional-1",
      rescueRequestId: "rescue-1",
      sosRequestId: "sos-1",
      reason: "Need help moving the Customer",
      requestedSupporterCount: 2,
      status: "active",
      supporterRecipientCount: 2,
      dispatcherRecipientCount: 1,
    }), { status: 200, headers: { "Content-Type": "application/json" } });
  };

  const result = await rescueService.createAdditionalRequest(
    "rescue-1",
    "  Need help moving the Customer  ",
    2,
  );

  assert.equal(request.url, "http://localhost:5080/api/rescue/rescue-1/additional-support");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), {
    reason: "Need help moving the Customer",
    requestedSupporterCount: 2,
  });
  assert.equal(result.supporterRecipientCount, 2);
  assert.equal(result.dispatcherRecipientCount, 1);
});

test(reportCaseTitle("submitting rescue completion sends image evidence as multipart form data", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      rescueRequestId: "rescue-1",
      status: "reserved",
      completionImageUrl: "https://example.test/evidence.jpg",
      submittedAt: "2026-11-13T09:00:00Z",
    }), { status: 200, headers: { "Content-Type": "application/json" } });
  };
  const image = new Blob(["completion evidence"], { type: "image/jpeg" });

  const result = await rescueService.submitCompletion("rescue-1", image);

  assert.equal(request.url, "http://localhost:5080/api/rescue/rescue-1/completion");
  assert.equal(request.options.method, "POST");
  assert.ok(request.options.body instanceof FormData);
  assert.equal(request.options.body.get("image").type, "image/jpeg");
  assert.equal(result.status, "reserved");
});

test(reportCaseTitle("dispatcher reward queue and decisions use staff-scoped endpoints", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push({ url, options });
    if (options.method === "GET") {
      return new Response(JSON.stringify({
        items: [{ rescueRequestId: "rescue-1", completionImageUrl: "https://example.test/proof.jpg" }],
        totalCount: 1, page: 1, pageSize: 20, totalPages: 1,
      }), { status: 200 });
    }
    return new Response(JSON.stringify({
      rescueRequestId: "rescue-1", status: "completed", rewardReviewStatus: "approved", awardedPoints: 5,
    }), { status: 200 });
  };

  const queue = await rescueService.getPendingReviews();
  const decision = await rescueService.reviewCompletion("rescue-1", true, "Verified");

  assert.equal(queue.totalCount, 1);
  assert.equal(requests[0].url, "http://localhost:5080/api/rescue-reviews?page=1&pageSize=20");
  assert.equal(requests[1].url, "http://localhost:5080/api/rescue-reviews/rescue-1/decision");
  assert.deepEqual(JSON.parse(requests[1].options.body), {
    approved: true,
    note: "Verified",
    overridePairLimit: false,
  });
  assert.equal(decision.awardedPoints, 5);
});

test(reportCaseTitle("dispatcher can record an approved pair-limit exception", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      rescueRequestId: "rescue-1", status: "completed", rewardReviewStatus: "approved", awardedPoints: 5, pairLimitOverridden: true,
    }), { status: 200 });
  };

  const result = await rescueService.reviewCompletion("rescue-1", true, "Evidence verified", {
    overridePairLimit: true,
  });

  assert.deepEqual(JSON.parse(request.options.body), {
    approved: true,
    note: "Evidence verified",
    overridePairLimit: true,
  });
  assert.equal(result.pairLimitOverridden, true);
});

test(reportCaseTitle("dispatcher rejection requires a reason before making a request", reportTitles), async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return new Response(); };
  await assert.rejects(
    rescueService.reviewCompletion("rescue-1", false, "  "),
    /rejection reason/i,
  );
  assert.equal(called, false);
});

test(reportCaseTitle("rescue page exposes mode, current requests, and accepted history controls", reportTitles), async () => {
  const html = await readFile(new URL("../pages/rescue/rescue-management.html", import.meta.url), "utf8");
  const page = await readFile(new URL("../js/pages/rescueManagementPage.js", import.meta.url), "utf8");
  const app = await readFile(new URL("../js/app.js", import.meta.url), "utf8");

  assert.match(html, /data-rescue-mode-toggle/);
  assert.match(html, /data-rescue-heading-description/);
  assert.doesNotMatch(html, /Choose whether you are ready/);
  assert.doesNotMatch(html, /Support availability/);
  assert.doesNotMatch(html, /data-rescue-mode-description/);
  assert.match(html, /data-rescue-panel="requests"/);
  assert.match(html, /data-rescue-panel="history"/);
  assert.match(html, /data-rescue-review-panel/);
  assert.match(html, /data-support-assignment-list/);
  assert.match(page, /rescues\.listRescues\(\)/);
  assert.match(page, /rescues\.acceptRescue\(item\.sosRequestId\)/);
  assert.match(page, /rescues\.getDetail\(accepted\.rescueRequestId\)/);
  assert.match(page, /View details/);
  assert.match(page, /openRescueDetail\(\{ rescueRequestId: accepted\.rescueRequestId \}\)/);
  assert.match(page, /Additional Rescue Requests/);
  assert.match(page, /requestedSupporterCount/);
  assert.match(page, /count\.type = "number"/);
  assert.match(page, /count\.min = "1"/);
  assert.match(page, /count\.max = "2"/);
  assert.doesNotMatch(page, /Identity and exact location appear after you accept/);
  assert.doesNotMatch(page, /Support accepted/);
  assert.match(page, /rescues\.getHistory\(nextPage, HISTORY_PAGE_SIZE\)/);
  assert.match(page, /assignments\.listPending\(\)/);
  assert.match(page, /assignments\.respond\(item\.assignmentId, accept\)/);
  assert.doesNotMatch(page, /ASSIGNMENT_RESPONSE_SECONDS/);
  assert.doesNotMatch(page, /No Supporter after 60 seconds/);
  assert.match(page, /sos:notification-received/);
  assert.match(page, /sos:sos-updated/);
  assert.match(page, /sos:rescue-status-changed/);
  assert.doesNotMatch(page, /setInterval/);
  assert.match(app, /onSosUpdated/);
  assert.match(app, /onRescueStatusChanged/);
  assert.match(app, /sos_cancelled/);
  assert.match(app, /additional_rescue_support/);
  assert.match(app, /reinforcement_invitation\.mp3/);
  assert.match(app, /\["Customer", "Supporter", "Dispatcher"\]\.includes\(activeSession\?\.role\)/);
  assert.match(app, /if \(nextNotification\) publishReceivedNotification\(nextNotification\)/);
  assert.match(app, /onNotificationReceived\(publishReceivedNotification\)/);
  assert.doesNotMatch(page, /innerHTML/);
  const reviewPage = await readFile(new URL("../js/pages/rescueReviewPage.js", import.meta.url), "utf8");
  assert.match(reviewPage, /rescues\.getPendingReviews/);
  assert.match(reviewPage, /rescues\.getReviewDetail/);
  assert.match(reviewPage, /rescues\.reviewCompletion/);
  assert.match(reviewPage, /rewardPolicy/);
  assert.match(reviewPage, /recentRewards/);
  assert.doesNotMatch(reviewPage, /innerHTML/);
  const detailHtml = await readFile(new URL("../pages/rescue/rescue-detail.html", import.meta.url), "utf8");
  const detailPage = await readFile(new URL("../js/pages/rescueDetailPage.js", import.meta.url), "utf8");
  const mapPage = await readFile(new URL("../js/pages/mapPage.js", import.meta.url), "utf8");
  assert.match(detailHtml, /data-feature="rescue-detail"/);
  assert.match(detailPage, /rescues\.getDetail\(rescueRequestId\)/);
  assert.match(detailPage, /sos:sos-updated/);
  assert.match(detailPage, /sos:rescue-status-changed/);
  assert.match(detailPage, /load\(\{ silent: true \}\)/);
  assert.match(detailPage, /Get directions to SOS location/);
  assert.match(detailPage, /requesterAvatarUrl/);
  assert.match(detailPage, /requesterPhoneNumber/);
  assert.doesNotMatch(detailPage, /Call now/);
  assert.doesNotMatch(detailPage, /Copy phone number/);
  assert.doesNotMatch(detailPage, /navigator\.clipboard/);
  assert.match(detailPage, /Additional Rescue Requests/);
  assert.match(detailPage, /count\.type = "number"/);
  assert.match(detailPage, /Complete support with photo/);
  assert.match(detailPage, /rescues\.submitCompletion/);
  assert.match(detailPage, /Cancel accepted rescue/);
  assert.match(detailPage, /rescues\.cancelRescue\(detail\.rescueRequestId, reason\)/);
  assert.match(detailPage, /input\.required = true/);
  assert.match(detailPage, /input\.maxLength = 500/);
  assert.doesNotMatch(detailPage, /Exact SOS location/);
  assert.match(detailPage, /directionsAutoStart/);
  assert.match(mapPage, /openRequestedDirections/);
  assert.doesNotMatch(detailPage, /innerHTML/);
});

test(reportCaseTitle("rescue detail builds a map directions URL for the exact SOS location", reportTitles), async () => {
  const { directionsUrl } = await import("../js/pages/rescueDetailPage.js");
  const url = new URL(directionsUrl({
    requesterName: "Nguyen An",
    latitude: 10.7769,
    longitude: 106.7009,
  }));

  assert.match(decodeURIComponent(url.pathname), /\/SOS\.Web\/pages\/map\/map\.html$/);
  assert.equal(url.searchParams.get("directionsLat"), "10.7769");
  assert.equal(url.searchParams.get("directionsLng"), "106.7009");
  assert.equal(url.searchParams.get("directionsLabel"), "SOS location for Nguyen An");
  assert.equal(url.searchParams.get("directionsAutoStart"), "true");
});
