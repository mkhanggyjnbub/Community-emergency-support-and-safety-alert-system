import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "code preview and add use the same Profile connection identity": "[UT574-01] PreviewAndAddByCode_CodePreviewAndAddUseTheSameProfileConnectionIdentity_CodePreviewAndAddUseTheSameProfileConnectionIdentity",
  "Profile updates send multipart data through the shared API client": "[UT561-01] UpdateProfile_SendMultipartDataThroughTheSharedAPIClient_UpdatesSendMultipartDataThroughTheSharedAPIClient"
};

import { test } from "vitest";
import assert from "node:assert/strict";
import { access, readFile } from "node:fs/promises";

const values = new Map([["accessToken", "test-token"]]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { safetyCircleService } = await import("../js/services/safetyCircleService.js");
const { profileService } = await import("../js/services/profileService.js");

test(reportCaseTitle("code preview and add use the same Profile connection identity", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push({ url, options });
    return new Response(JSON.stringify(requests.length === 1
      ? { connectionCode: "ABC12345", fullName: "Neighbor", userType: "Customer" }
      : { circleMemberId: "member-id", memberUserId: "user-id", fullName: "Neighbor", status: "accepted" }));
  };

  const preview = await safetyCircleService.previewMemberByCode("ABC12345");
  const added = await safetyCircleService.addMemberByCode(preview.connectionCode);

  assert.equal(requests[0].url, "http://localhost:5080/api/SafetyCircle/member-preview?code=ABC12345");
  assert.equal(requests[1].url, "http://localhost:5080/api/SafetyCircle/members/by-code");
  assert.equal(requests[1].options.method, "POST");
  assert.equal(JSON.parse(requests[1].options.body).code, "ABC12345");
  assert.equal(requests[1].options.headers.Authorization, "Bearer test-token");
  assert.equal(added.status, "accepted");
});

test(reportCaseTitle("add and join code entry open from Safety Circle popups", reportTitles), async () => {
  const [html, pageSource, appSource] = await Promise.all([
    readFile(new URL("../pages/safety-circle/safety-circle.html", import.meta.url), "utf8"),
    readFile(new URL("../js/pages/safetyCirclePage.js", import.meta.url), "utf8"),
    readFile(new URL("../js/app.js", import.meta.url), "utf8"),
  ]);

  assert.match(html, /<button[^>]+data-add-member/);
  assert.match(html, /<button[^>]+data-join-circle/);
  assert.doesNotMatch(html, /join\.html/);
  assert.match(pageSource, /openCircleCodeDialog/);
  assert.match(pageSource, /createModal\(\{ title: addMode/);
  assert.match(pageSource, /previewMemberByCode/);
  assert.match(pageSource, /getJoinPreview/);
  assert.doesNotMatch(appSource, /safetyCircleJoinPage/);
  await assert.rejects(access(new URL("../pages/safety-circle/join.html", import.meta.url)));
  await assert.rejects(access(new URL("../js/pages/safetyCircleJoinPage.js", import.meta.url)));
});

test(reportCaseTitle("Profile updates send multipart data through the shared API client", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: { fullName: "Neighbor" } }));
  };
  const form = new FormData();
  form.append("fullName", "Neighbor");

  const profile = await profileService.updateProfile(form);

  assert.equal(request.url, "http://localhost:5080/api/profile");
  assert.equal(request.options.method, "PUT");
  assert.equal(request.options.headers.Authorization, "Bearer test-token");
  assert.equal(request.options.headers["Content-Type"], undefined);
  assert.equal(request.options.body.get("fullName"), "Neighbor");
  assert.equal(profile.fullName, "Neighbor");
});
