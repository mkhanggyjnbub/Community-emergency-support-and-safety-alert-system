import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "dispatcher monitoring includes the closed-request endpoint": "[UT576-01] DispatcherMonitoringAndTracking_DispatcherMonitoringIncludesTheClosedRequestEndpoint_DispatcherMonitoringIncludesTheClosedRequestEndpoint",
  "dispatcher tracking uses the protected SOS tracking endpoint": "[UT576-02] DispatcherMonitoringAndTracking_DispatcherTrackingUsesTheProtectedSOSTrackingEndpoint_DispatcherTrackingUsesTheProtectedSOSTrackingEndpoint",
  "SOS map details load contact data from the protected detail endpoint": "[UT577-01] SOSMapDetail_SOSMapDetailsLoadContactDataFromTheProtectedDetailEndpoint_SOSMapDetailsLoadContactDataFromTheProtectedDetailEndpoint"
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
const { supportWaitState } = await import("../js/pages/sosMonitoringPage.js");

test(reportCaseTitle("support warning starts after 60 seconds and ends when support is active", reportTitles), () => {
  const triggeredAt = "2026-11-16T02:00:00Z";
  const now = Date.parse("2026-11-16T02:01:00Z");

  assert.deepEqual(supportWaitState(triggeredAt, "pending", 0, now - 1000), {
    visible: true,
    expired: false,
    remainingSeconds: 1,
  });
  assert.deepEqual(supportWaitState(triggeredAt, "pending", 0, now + 1), {
    visible: true,
    expired: true,
    remainingSeconds: 0,
  });
  assert.equal(supportWaitState(triggeredAt, "active", 1, now).visible, false);
});

test(reportCaseTitle("dispatcher monitoring includes the closed-request endpoint", reportTitles), async () => {
  let requestUrl;
  globalThis.fetch = async (url) => {
    requestUrl = url;
    return new Response(JSON.stringify([]), {
      status: 200,
      headers: { "Content-Type": "application/json" },
    });
  };

  const result = await sosService.listMonitoringRequests();

  assert.deepEqual(result, []);
  assert.equal(requestUrl, "http://localhost:5080/api/sosrequest/monitoring");
});

test(reportCaseTitle("dispatcher tracking uses the protected SOS tracking endpoint", reportTitles), async () => {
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

test(reportCaseTitle("SOS map details load contact data from the protected detail endpoint", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({
      sosRequestId: "sos-1",
      requesterName: "Nguyen An",
      requesterPhoneNumber: "0909123456",
      requesterAvatarUrl: "https://example.test/avatar.jpg",
    }), { status: 200, headers: { "Content-Type": "application/json" } });
  };

  const result = await sosService.getMapDetails("sos-1");

  assert.equal(request.url, "http://localhost:5080/api/sosrequest/sos-1/map-details");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer dispatcher-token");
  assert.equal(result.requesterPhoneNumber, "0909123456");
});

test(reportCaseTitle("dispatcher can list every Supporter and send a targeted invitation", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push({ url, options });
    if (options.method === "GET") {
      return new Response(JSON.stringify([
        { supporterUserId: "supporter-1", fullName: "Ready Supporter", isReadyToHelp: true, isOnline: true, canInvite: true },
        { supporterUserId: "supporter-2", fullName: "Offline Supporter", isReadyToHelp: false, isOnline: false, canInvite: false },
      ]), { status: 200, headers: { "Content-Type": "application/json" } });
    }
    return new Response(JSON.stringify({
      sosRequestId: "sos-1",
      supporterUserId: "supporter-1",
      alreadyInvited: false,
    }), { status: 200, headers: { "Content-Type": "application/json" } });
  };

  const supporters = await sosService.listSupporterCandidates("sos-1");
  const invitation = await sosService.inviteSupporter("sos-1", "supporter-1");

  assert.equal(supporters.length, 2);
  assert.equal(supporters[1].isReadyToHelp, false);
  assert.equal(requests[0].url, "http://localhost:5080/api/dispatcher/rescue-requests/sos-1/supporters");
  assert.equal(requests[1].url, "http://localhost:5080/api/dispatcher/rescue-requests/sos-1/supporter-invitations");
  assert.equal(requests[1].options.method, "POST");
  assert.deepEqual(JSON.parse(requests[1].options.body), { supporterUserId: "supporter-1" });
  assert.equal(invitation.supporterUserId, "supporter-1");
});

test(reportCaseTitle("View Rescue Request exposes monitoring and targeted Supporter invitation controls", reportTitles), async () => {
  const html = await readFile(new URL("../pages/sos/sos-monitoring.html", import.meta.url), "utf8");
  const page = await readFile(new URL("../js/pages/sosMonitoringPage.js", import.meta.url), "utf8");
  const app = await readFile(new URL("../js/app.js", import.meta.url), "utf8");

  assert.match(html, /data-feature="sos-monitoring"/);
  assert.match(html, /data-sos-list/);
  assert.match(html, /data-sos-detail/);
  assert.match(html, /<h1>View Rescue Request<\/h1>/);
  assert.match(html, /data-sos-total/);
  assert.match(html, /data-sos-waiting/);
  assert.match(html, /data-sos-progress/);
  assert.match(html, /data-sos-supporters/);
  assert.match(html, /data-sos-filter="waiting"/);
  assert.match(html, /data-sos-filter="progress"/);
  assert.match(html, /data-sos-filter="resolved"/);
  assert.doesNotMatch(html, /data-sos-filter="all"/);
  assert.doesNotMatch(html, /data-sos-filter="danger"/);
  assert.match(html, /data-supporter-picker/);
  assert.match(html, /data-additional-request-context/);
  assert.match(html, /data-supporter-search/);
  assert.match(html, /data-supporter-area-filter/);
  assert.match(html, /All areas/);
  assert.match(html, /Ready to help/);
  assert.match(page, /services\.listMonitoringRequests\(\)/);
  assert.match(page, /"resolved", "completed", "closed", "cancelled"/);
  assert.match(page, /services\.getTracking\(selectedId\)/);
  assert.match(page, /sos:rescue-status-changed/);
  assert.match(page, /sos:location-updated/);
  assert.match(page, /Assigned Supporters/);
  assert.match(page, /Additional Supporters requested/);
  assert.match(page, /activeAdditionalRescueRequests/);
  assert.match(page, /dataset\.additionalRequestAlert/);
  assert.match(page, /Coordinate Additional Rescue Request/);
  assert.match(page, /Invite selected Supporters/);
  assert.match(page, /openSupporterPicker\(trigger, requests\)/);
  assert.doesNotMatch(page, /additional-rescue-requests\.html/);
  assert.doesNotMatch(page, /function reinforcementGroup/);
  assert.match(page, /supporterProgressStage\(supporter\.status\)/);
  assert.match(page, /"sos-supporter-progress"/);
  assert.doesNotMatch(page, /rescueProgress\(tracking\)/);
  assert.match(page, /progressBar\(item\.progressStage, "sos-request-progress"\)/);
  assert.match(page, /Supporter on the way/);
  assert.match(page, /candidate\.avatarUrl/);
  assert.match(page, /candidate\.isOnline/);
  assert.match(page, /supporter-presence/);
  assert.match(page, /supporter\.supporterAvatarUrl/);
  assert.match(page, /supporter\.supporterPhoneNumber/);
  assert.match(page, /sos-supporter-row__phone/);
  assert.match(page, /phone\.href = `tel:/);
  assert.match(page, /profile photo/);
  assert.match(page, /directionsAutoStart/);
  assert.match(page, /\/pages\/map\/map\.html/);
  assert.doesNotMatch(page, /google\.com\/maps/);
  assert.doesNotMatch(page, /sos-tracking__coordinates/);
  assert.doesNotMatch(page, /sos-request-row__location/);
  assert.match(page, /Nearby eligible Supporters have been invited automatically/);
  assert.match(page, /SUPPORT_WAIT_SECONDS = 60/);
  assert.match(page, /No Supporter after 60 seconds/);
  assert.match(page, /supportWaitIndicator\(tracking/);
  assert.match(page, /Choose Supporter/);
  assert.match(page, /services\.listSupporterCandidates\(selectedId\)/);
  assert.match(page, /candidateAreaKey/);
  assert.match(page, /services\.inviteSupporter\(selectedId, id\)/);
  assert.match(page, /Accept confirms the rescue/);
  assert.doesNotMatch(page, /innerHTML/);
  assert.match(app, /session\?\.role !== "Dispatcher"/);
  assert.match(app, /mountSosMonitoringPage/);
});
