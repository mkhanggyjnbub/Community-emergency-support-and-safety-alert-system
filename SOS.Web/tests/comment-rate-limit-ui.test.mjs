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

test.each([[30, "seconds"], [2, "seconds"], [1, "second"]])(
  "429 displays the English retry message for %i %s and keeps the draft", async (seconds, unit) => {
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
  },
);
