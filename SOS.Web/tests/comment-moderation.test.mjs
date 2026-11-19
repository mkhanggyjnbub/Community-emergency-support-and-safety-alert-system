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

test("hidden submission shows moderation notice without rendering the comment", async () => {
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

test("moderation error preserves draft for retry", async () => {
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
