import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "[UT107-17] CreateComment_RateLimitedResponse_ExposesStableCodeAndRetryDelay": "[UT524-01] CommentSubmissionErrorTransport_RateLimitedResponse_ExposesStableCodeAndRetryDelay",
  "[UT107-18] CreateComment_DuplicateResponse_ExposesConflictCode": "[UT524-02] CommentSubmissionErrorTransport_DuplicateResponse_ExposesConflictCode",
  "[UT107-19] CreateComment_ModerationUnavailable_ExposesRetryableError": "[UT524-03] CommentSubmissionErrorTransport_ModerationUnavailable_ExposesRetryableError"
};

import assert from "node:assert/strict";
import { test } from "vitest";

const values = new Map();
globalThis.window = { location: new URL("http://localhost:8080/"), localStorage: {
  getItem: key => values.get(key) ?? null,
  setItem: (key, value) => values.set(key, value),
  removeItem: key => values.delete(key),
} };

const { ApiClient } = await import("../js/api/apiClient.js");

// Chức năng: tạo bình luận. Arrange: API trả 429, mã lỗi ổn định và Retry-After 37 giây.
// Act: gửi POST. Assert: client giữ nguyên mã lỗi, thời gian chờ và thông báo để UI xử lý.
test(reportCaseTitle("[UT107-17] CreateComment_RateLimitedResponse_ExposesStableCodeAndRetryDelay", reportTitles), async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({
    code: "COMMENT_RATE_LIMIT_EXCEEDED",
    message: "Wait before commenting again.",
    retryAfterSeconds: 37,
  }), {
    status: 429,
    headers: { "Content-Type": "application/json", "Retry-After": "37" },
  });

  await assert.rejects(
    new ApiClient("http://api.test").post("/comments", {}),
    error => error.status === 429
      && error.code === "COMMENT_RATE_LIMIT_EXCEEDED"
      && error.retryAfter === 37
      && error.message === "Wait before commenting again.",
  );
});

// Chức năng: chống bình luận trùng. Arrange: API trả 409 DUPLICATE_COMMENT.
// Act: gửi POST. Assert: client chuyển đúng mã xung đột cho người dùng.
test(reportCaseTitle("[UT107-18] CreateComment_DuplicateResponse_ExposesConflictCode", reportTitles), async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({
    code: "DUPLICATE_COMMENT",
    message: "Duplicate comment.",
  }), { status: 409, headers: { "Content-Type": "application/json" } });

  await assert.rejects(
    new ApiClient("http://api.test").post("/comments", {}),
    error => error.status === 409 && error.code === "DUPLICATE_COMMENT",
  );
});

// Chức năng: dự phòng kiểm duyệt bình luận. Arrange: API trả 503 với mã lỗi kiểm duyệt.
// Act: gửi POST. Assert: client giữ trạng thái lỗi để có thể thử lại.
test(reportCaseTitle("[UT107-19] CreateComment_ModerationUnavailable_ExposesRetryableError", reportTitles), async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({
    code: "COMMENT_MODERATION_UNAVAILABLE",
    message: "Kiểm duyệt tạm thời không khả dụng.",
    retryAfterSeconds: 5,
  }), { status: 503, headers: { "Content-Type": "application/json", "Retry-After": "5" } });
  await assert.rejects(
    new ApiClient("http://api.test").post("/comments", {}),
    error => error.status === 503 && error.code === "COMMENT_MODERATION_UNAVAILABLE",
  );
});
