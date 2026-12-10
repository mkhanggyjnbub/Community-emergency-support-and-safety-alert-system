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

async function assertRetryMessage(seconds, unit) {
    commentService.create.mockRejectedValue(Object.assign(new Error("Limited"), { status: 429, retryAfter: seconds }));
    section = createMapComments("checkpoint", "target", { role: "Customer", loginType: "USER" });
    document.body.append(section);
    const input = section.querySelector("textarea");
    input.value = "Keep this draft";
    input.dispatchEvent(new Event("input"));
    section.querySelector("form").dispatchEvent(new Event("submit", { bubbles: true, cancelable: true }));
    await vi.waitFor(() => expect(section.textContent).toContain(
      `You are posting comments too quickly. Please try again in ${seconds} ${unit}.`));
    expect(input.value).toBe("Keep this draft");
    expect(section.querySelector('button[type="submit"]').disabled).toBe(true);
    expect(commentService.create).toHaveBeenCalledTimes(1);
}

// Chức năng: hiển thị giới hạn bình luận. Arrange: API trả Retry-After 30 giây.
// Act: gửi bản nháp. Assert: thông báo đúng số giây, giữ bản nháp và khóa nút gửi.
test("[UT107-20] CreateComment_ThirtySecondRetry_PreservesDraftAndDisablesSubmit", () =>
  assertRetryMessage(30, "seconds"));

// Chức năng: hiển thị giới hạn bình luận. Arrange: API trả Retry-After 2 giây.
// Act: gửi bản nháp. Assert: dùng đơn vị số nhiều, giữ bản nháp và khóa nút gửi.
test("[UT107-21] CreateComment_TwoSecondRetry_UsesPluralMessageAndPreservesDraft", () =>
  assertRetryMessage(2, "seconds"));

// Chức năng: hiển thị giới hạn bình luận. Arrange: API trả Retry-After 1 giây.
// Act: gửi bản nháp. Assert: dùng đơn vị số ít, giữ bản nháp và khóa nút gửi.
test("[UT107-22] CreateComment_OneSecondRetry_UsesSingularMessageAndPreservesDraft", () =>
  assertRetryMessage(1, "second"));

// Chức năng: tạo bình luận. Arrange: API trả thành công nhưng thiếu trường cooldownSeconds.
// Act: gửi nội dung. Assert: UI áp dụng thời gian chờ dự phòng 10 giây theo BR-307.
test("[UT107-25] CreateComment_MissingCooldownInResponse_UsesTenSecondFallback", async () => {
  commentService.create.mockResolvedValue({ status: "published" });
  section = createMapComments("checkpoint", "target", { role: "Customer", loginType: "USER" });
  document.body.append(section);
  const input = section.querySelector("textarea");
  input.value = "A new comment";
  input.dispatchEvent(new Event("input"));
  section.querySelector("form").dispatchEvent(new Event("submit", { bubbles: true, cancelable: true }));
  await vi.waitFor(() => expect(commentService.create).toHaveBeenCalledTimes(1));
  await vi.waitFor(() => expect(section.querySelector('button[type="submit"]').textContent).toContain("Wait 10s"));
});
