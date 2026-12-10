// @vitest-environment jsdom
import { afterEach, expect, test, vi } from "vitest";

vi.mock("../js/components/reportForm.js", () => ({ openReportForm: vi.fn() }));

vi.mock("../js/services/commentService.js", () => ({ commentService: {
  list: vi.fn(async () => ({ items: [], page: 1, totalPages: 0, totalCount: 0 })),
  create: vi.fn(),
} }));

import { commentService } from "../js/services/commentService.js";
import { createMapComments } from "../js/components/mapComments.js";

let section;
afterEach(() => {
  section?.destroy();
  document.body.replaceChildren();
  vi.clearAllMocks();
});

// Chức năng: tạo bình luận bị ẩn. Arrange: dịch vụ trả status hidden.
// Act: gửi nội dung. Assert: thông báo kiểm duyệt xuất hiện và bình luận không được render công khai.
test("[UT107-23] CreateComment_HiddenSubmission_ShowsNoticeWithoutRendering", async () => {
  commentService.create.mockResolvedValue({ status: "hidden", cooldownSeconds: 10 });
  section = createMapComments("checkpoint", "target", { role: "Customer", loginType: "USER" });
  document.body.append(section);
  const details = section.querySelector("details");
  details.open = true;
  details.dispatchEvent(new Event("toggle"));
  await vi.waitFor(() => expect(commentService.list).toHaveBeenCalled());
  const input = section.querySelector("textarea");
  input.value = "Hidden content";
  input.dispatchEvent(new Event("input"));
  section.querySelector("form").dispatchEvent(new Event("submit", { bubbles: true, cancelable: true }));
  await vi.waitFor(() => expect(section.textContent).toContain("Your comment was saved but hidden for violating community guidelines."));
  expect(input.value).toBe("");
  expect(section.querySelector(".map-comment")).toBeNull();
});

// Chức năng: tạo bình luận khi kiểm duyệt lỗi. Arrange: dịch vụ trả 503.
// Act: gửi nội dung. Assert: giữ bản nháp và không render bình luận chưa được lưu.
test("[UT107-24] CreateComment_ModerationError_PreservesDraftForRetry", async () => {
  commentService.create.mockRejectedValue(Object.assign(new Error("Comment moderation is temporarily unavailable. Please try again."), {
    status: 503, code: "COMMENT_MODERATION_UNAVAILABLE",
  }));
  section = createMapComments("checkpoint", "target", { role: "Customer", loginType: "USER" });
  document.body.append(section);
  const input = section.querySelector("textarea");
  input.value = "Keep this draft";
  input.dispatchEvent(new Event("input"));
  section.querySelector("form").dispatchEvent(new Event("submit", { bubbles: true, cancelable: true }));
  await vi.waitFor(() => expect(section.textContent).toContain("temporarily unavailable"));
  expect(input.value).toBe("Keep this draft");
  expect(section.querySelector(".map-comment")).toBeNull();
});
