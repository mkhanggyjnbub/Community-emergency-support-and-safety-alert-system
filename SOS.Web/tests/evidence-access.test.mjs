import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "[UT129-07] SendEvidenceAccess_SelectedScope_SendsRequestedPermissions": "[UT545-01] Send_SelectedScope_SendsRequestedPermissions",
  "[UT129-08] SendEvidenceAccess_AllActiveEvidence_SendsCollectedIds": "[UT546-01] SendAllActive_AllActiveEvidence_SendsCollectedIds",
  "[UT130-06] ExportEvidenceAccess_ApprovedGrant_ReturnsZipArchive": "[UT544-01] ExportAccess_ApprovedGrant_ReturnsZipArchive"
};

import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([["accessToken", "admin-token"], ["authSessionId", "session-1"]]);
globalThis.window = { location: new URL("http://localhost:8080/"), localStorage: {
  getItem: (key) => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: (key) => values.delete(key),
} };

const { evidenceAccessService } = await import("../js/services/evidenceAccessService.js");

// Mục đích: gửi yêu cầu truy cập đúng phạm vi bằng chứng và quyền đã chọn.
test(reportCaseTitle("[UT129-07] SendEvidenceAccess_SelectedScope_SendsRequestedPermissions", reportTitles), async () => {
  // Arrange: Giả lập API và chuẩn bị một bằng chứng với quyền xem.
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: { requestId: "request-1" } }));
  };
  const body = { targetUserId: "user-1", targetSosRequestId: "sos-1", reason: "Incident review",
    allEvidenceForSos: false, evidenceIds: ["evidence-1"], permissions: ["view"] };
  // Act: Gửi yêu cầu truy cập.
  await evidenceAccessService.send(body);
  // Assert: API nhận đúng URL, phương thức, payload và token đăng nhập.
  assert.equal(request.url, "http://localhost:5080/api/evidence-access/send");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), body);
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
});

// Mục đích: thu thập các bằng chứng đang hoạt động trước khi gửi yêu cầu truy cập toàn bộ.
test(reportCaseTitle("[UT129-08] SendEvidenceAccess_AllActiveEvidence_SendsCollectedIds", reportTitles), async () => {
  // Arrange: API metadata trả về hai bằng chứng đang hoạt động.
  const calls = [];
  globalThis.fetch = async (url, options = {}) => {
    calls.push({ url, options });
    if (String(url).includes("/metadata?")) return new Response(JSON.stringify({ success: true, data: {
      evidence: [{ evidenceId: "evidence-1" }, { evidenceId: "evidence-2" }],
    } }));
    return new Response(JSON.stringify({ success: true, data: { requestId: "request-1" } }));
  };
  // Act: Gửi yêu cầu cho toàn bộ bằng chứng đang hoạt động.
  await evidenceAccessService.sendAllActive("user-1", "Incident review");
  // Assert: Dịch vụ lấy metadata trước rồi gửi đủ hai ID và quyền xem/xuất.
  assert.equal(calls.length, 2);
  assert.match(calls[0].url, /\/evidence-access\/send\/metadata\?/);
  assert.match(calls[0].url, /userId=user-1/);
  assert.deepEqual(JSON.parse(calls[1].options.body), {
    targetUserId: "user-1", targetSosRequestId: null, reason: "Incident review",
    allEvidenceForSos: false, evidenceIds: ["evidence-1", "evidence-2"], permissions: ["view", "export"],
  });
});

// Mục đích: kiểm tra cấu trúc trang theo dõi yêu cầu truy cập, thuộc cấp Architecture.
test(reportCaseTitle("[UT130-07] ViewEvidenceAccesses_PageMarkup_ShowsRequestMonitoring", reportTitles), async () => {
  // Arrange: Dùng file HTML của trang Evidence Access hiện tại.
  // Act: Đọc mã nguồn trang.
  const source = await readFile(new URL("../pages/evidence/evidence-access.html", import.meta.url), "utf8");
  // Assert: Trang có danh sách theo dõi và không có form gửi yêu cầu/OTP.
  assert.match(source, /<title>View Evidence Accesses \| Community SOS<\/title>/);
  assert.match(source, /<h1 id="page-title">View Evidence Accesses<\/h1>/);
  assert.match(source, /data-request-list/);
  assert.doesNotMatch(source, /data-request-form/);
  assert.doesNotMatch(source, /Target User ID/);
  assert.doesNotMatch(source, /name="otp"/i);
});

// Mục đích: xác minh trang dùng lớp service/API thay vì gọi HTTP trực tiếp, thuộc cấp Architecture.
test(reportCaseTitle("[UT130-08] ViewEvidenceAccesses_PageSource_DelegatesHttpToService", reportTitles), async () => {
  // Arrange: Dùng source của trang Evidence Access.
  // Act: Đọc module JavaScript của trang.
  const source = await readFile(new URL("../js/pages/evidenceAccessPage.js", import.meta.url), "utf8");
  // Assert: Trang không gọi fetch trực tiếp và vẫn gọi service xuất bằng chứng.
  assert.doesNotMatch(source, /\bfetch\s*\(/);
  assert.match(source, /evidenceAccessService/);
  assert.match(source, /Export Evidence Access/);
  assert.doesNotMatch(source, /Open Evidence/);
});

// Mục đích: xuất quyền truy cập đã được duyệt thành một tệp ZIP.
test(reportCaseTitle("[UT130-06] ExportEvidenceAccess_ApprovedGrant_ReturnsZipArchive", reportTitles), async () => {
  // Arrange: API giả lập trả về ZIP cho grant đã duyệt.
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(new Blob(["PK-test"], { type: "application/zip" }));
  };

  // Act: Yêu cầu xuất grant.
  const result = await evidenceAccessService.exportAccess("grant-1");

  // Assert: Gọi đúng endpoint bằng token và nhận ZIP.
  assert.equal(request.url, "http://localhost:5080/api/evidence-access/exports/grant-1");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
  assert.equal(result.type, "application/zip");
});
