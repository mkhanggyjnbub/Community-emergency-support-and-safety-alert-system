import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "[UT037-05] ViewEvidences_ValidApiEnvelope_ReturnsEvidenceList": "[UT550-01] GetAll_ValidApiEnvelope_ReturnsEvidenceList",
  "[UT034-06] CreateEvidencePin_ValidPin_SendsCreateRequest": "[UT548-01] CreatePin_ValidPin_SendsCreateRequest",
  "[UT035-08] EditEvidencePin_WrongCurrentPin_PreservesWebSession": "[UT547-01] ChangePin_WrongCurrentPin_PreservesWebSession",
  "[UT102-12] TriggerEvidencePin_InvalidLength_RejectsBeforeRequest": "[UT551-01] VerifyPin_InvalidLength_RejectsBeforeRequest",
  "[UT034-07] ManageEvidencePin_MismatchedOrUnchangedPin_RejectsBeforeRequest": "[UT549-01] CreatePinChangePin_MismatchedOrUnchangedPin_RejectsBeforeRequest",
  "[UT102-13] TriggerEvidencePin_WrongPin_PreservesAuthenticatedSession": "[UT551-02] VerifyPin_WrongPin_PreservesAuthenticatedSession"
};

import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([
  ["accessToken", "test-token"],
  ["authSessionId", "session-id"],
]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { evidenceApi } = await import("../js/api/evidenceApi.js");
const { evidenceService } = await import("../js/services/evidenceService.js");

// Mục đích: lấy danh sách Evidence của người dùng từ dữ liệu API hợp lệ.
test(reportCaseTitle("[UT037-05] ViewEvidences_ValidApiEnvelope_ReturnsEvidenceList", reportTitles), async () => {
  // Arrange: API giả lập trả về một nhóm bằng chứng cho người dùng đã đăng nhập.
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: [{ evidenceGroupId: "group-1" }] }));
  };

  // Act: Lấy danh sách bằng chứng.
  const items = await evidenceService.getAll("user-1");

  // Assert: Yêu cầu có token và danh sách được mở từ API envelope.
  assert.equal(request.url, "http://localhost:5080/api/evidence?userId=user-1");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer test-token");
  assert.equal(items[0].evidenceGroupId, "group-1");
});

// Mục đích: kiểm tra hợp đồng API và service Evidence, thuộc cấp Architecture.
test(reportCaseTitle("[UT102-14] ViewEvidence_WebClientContract_ExposesPinAndViewingOperations", reportTitles), () => {
  // Arrange: Hai module Evidence đã được import từ mã nguồn hiện hành.
  // Act: Liệt kê các thao tác được xuất bởi API và service.
  // Assert: Hai lớp công bố cùng tập thao tác PIN và xem bằng chứng.
  assert.deepEqual(Object.keys(evidenceApi), ["getAccess", "createPin", "changePin", "getAll", "getDetail", "verifyPin", "download"]);
  assert.deepEqual(Object.keys(evidenceService), ["getAccess", "createPin", "changePin", "getAll", "getDetail", "verifyPin", "download"]);
});

// Mục đích: kiểm tra bố cục trang Evidence chỉ cho xem và quản lý PIN, thuộc cấp Architecture.
test(reportCaseTitle("[UT103-01] ViewEvidence_PageMarkup_ShowsPinControlsWithoutMutation", reportTitles), async () => {
  // Arrange: Dùng file HTML Evidence hiện hành.
  // Act: Đọc mã nguồn trang Evidence.
  const source = await readFile(new URL("../pages/evidence/evidence.html", import.meta.url), "utf8");
  // Assert: Trang có PIN và hộp chi tiết, không có thao tác sửa/xóa bằng chứng.
  for (const marker of [
    "data-evidence-create",
    "data-evidence-settings",
    "data-editor-dialog",
    "data-edit",
    "data-delete",
    "data-disable-access",
  ]) {
    assert.equal(source.includes(marker), false, marker);
  }
  assert.match(source, /data-pin-dialog/);
  assert.match(source, /data-pin-manage-form/);
  assert.match(source, /name="currentPin"/);
  assert.match(source, /name="newPin"/);
  assert.match(source, /name="confirmPin"/);
  assert.match(source, /data-detail-dialog/);
  assert.equal(source.includes("data-lock"), false);
});

// Mục đích: yêu cầu nhập lại PIN cho mỗi lần xem chi tiết, thuộc cấp Architecture.
test(reportCaseTitle("[UT102-15] ViewEvidenceDetail_EachOpen_RequestsFreshPin", reportTitles), async () => {
  // Arrange: Dùng module trang Evidence hiện hành.
  // Act: Đọc mã nguồn xử lý xem chi tiết.
  const source = await readFile(new URL("../js/pages/evidencePage.js", import.meta.url), "utf8");
  // Assert: Không lưu PIN phiên và luôn mở hộp nhập PIN trước khi tải chi tiết.
  assert.equal(source.includes("let currentPin"), false);
  assert.equal(source.includes("ensureUnlocked"), false);
  assert.match(source, /const pin = await openPin\(\)/);
  assert.match(source, /getDetail\(session\.userId, groupId, pin\)/);
  assert.match(source, /renderMedia\(evidence\.attachments \|\| \[\], pin\)/);
});

// Mục đích: tạo Evidence PIN qua Web với xác nhận khớp.
test(reportCaseTitle("[UT034-06] CreateEvidencePin_ValidPin_SendsCreateRequest", reportTitles), async () => {
  // Arrange: API giả lập trả trạng thái đã có PIN.
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: { hasPin: true, isEnabled: true } }));
  };

  // Act: Tạo PIN sáu chữ số với xác nhận trùng khớp.
  const access = await evidenceService.createPin("user-1", "123456", "123456");

  // Assert: Web gửi đúng payload và nhận trạng thái có PIN.
  assert.equal(request.url, "http://localhost:5080/api/evidence/pin");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), {
    userId: "user-1",
    pin: "123456",
    confirmPin: "123456",
  });
  assert.equal(access.hasPin, true);
});

// Mục đích: lỗi PIN hiện tại không xóa phiên đăng nhập khi đổi Evidence PIN.
test(reportCaseTitle("[UT035-08] EditEvidencePin_WrongCurrentPin_PreservesWebSession", reportTitles), async () => {
  // Arrange: API giả lập trả 401 do PIN hiện tại sai.
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ message: "Current Evidence PIN is invalid." }), { status: 401 });
  };

  // Act: Thử đổi PIN với mã hiện tại sai.
  await assert.rejects(
    evidenceService.changePin("user-1", "123456", "654321", "654321"),
    /invalid/i,
  );

  // Assert: Yêu cầu PUT hợp lệ và token đăng nhập vẫn còn.
  assert.equal(request.url, "http://localhost:5080/api/evidence/pin");
  assert.equal(request.options.method, "PUT");
  assert.deepEqual(JSON.parse(request.options.body), {
    userId: "user-1",
    currentPin: "123456",
    newPin: "654321",
    confirmNewPin: "654321",
  });
  assert.equal(values.get("accessToken"), "test-token");
});

// Mục đích: chặn PIN sai độ dài trước khi gọi API xác minh.
test(reportCaseTitle("[UT102-12] TriggerEvidencePin_InvalidLength_RejectsBeforeRequest", reportTitles), async () => {
  // Arrange: Theo dõi số lần fetch được gọi.
  let called = false;
  globalThis.fetch = async () => { called = true; return new Response(); };
  // Act: Xác minh PIN chỉ có ba chữ số.
  await assert.rejects(evidenceService.verifyPin("user-1", "123"), /6 digits/);
  // Assert: Dịch vụ từ chối trước khi gửi HTTP.
  assert.equal(called, false);
});

// Mục đích: chặn xác nhận PIN không khớp hoặc PIN mới trùng PIN cũ trước khi gọi API.
test(reportCaseTitle("[UT034-07] ManageEvidencePin_MismatchedOrUnchangedPin_RejectsBeforeRequest", reportTitles), async () => {
  // Arrange: Theo dõi số lần gọi HTTP và chuẩn bị PIN không hợp lệ.
  let called = false;
  globalThis.fetch = async () => { called = true; return new Response(); };

  // Act: Thử tạo PIN không khớp và đổi sang chính PIN cũ.
  await assert.rejects(evidenceService.createPin("user-1", "123456", "654321"), /does not match/i);
  await assert.rejects(
    evidenceService.changePin("user-1", "123456", "123456", "123456"),
    /must be different/i,
  );
  // Assert: Cả hai trường hợp bị chặn trước HTTP.
  assert.equal(called, false);
});

// Mục đích: nhập sai Evidence PIN không xóa phiên Web đang đăng nhập.
test(reportCaseTitle("[UT102-13] TriggerEvidencePin_WrongPin_PreservesAuthenticatedSession", reportTitles), async () => {
  // Arrange: API giả lập trả 401 do PIN sai.
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "Evidence PIN is invalid." }), { status: 401 });
  // Act: Thử xác minh PIN sai.
  await assert.rejects(evidenceService.verifyPin("user-1", "000000"), /invalid/i);
  // Assert: Token phiên đăng nhập vẫn còn.
  assert.equal(values.get("accessToken"), "test-token");
});
