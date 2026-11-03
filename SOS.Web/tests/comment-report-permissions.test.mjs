// @vitest-environment jsdom
import { afterEach, expect, test, vi } from "vitest";

vi.mock("../js/services/commentService.js", () => ({
  commentService: {
    list: vi.fn(async () => ({
      items: [{ commentId: "comment", content: "Text", author: { fullName: "Author" },
        createdAt: "2026-11-01T00:00:00Z", pendingReportCount: 2, canDelete: false, canReport: false }],
      page: 1, totalPages: 1, totalCount: 1,
    })),
  },
}));

import { createMapComments } from "../js/components/mapComments.js";

let section;
afterEach(() => {
  section?.destroy();
  document.body.replaceChildren();
});

test.each(["MapModerator", "Customer", "Supporter"])("%s cannot open report review controls", async (role) => {
  section = createMapComments("checkpoint", "target", { role, loginType: role === "MapModerator" ? "STAFF" : "USER" });
  document.body.append(section);
  const details = section.querySelector("details");
  details.open = true;
  details.dispatchEvent(new Event("toggle"));
  await vi.waitFor(() => expect(section.querySelector(".map-comment")).not.toBeNull());
  expect(section.textContent).not.toContain("Review reports");
});

test("Administrator retains the existing comment report review entry point", async () => {
  section = createMapComments("checkpoint", "target", { role: "Administrator", loginType: "STAFF" });
  document.body.append(section);
  const details = section.querySelector("details");
  details.open = true;
  details.dispatchEvent(new Event("toggle"));
  await vi.waitFor(() => expect(section.textContent).toContain("Review reports (2)"));
  expect(section.querySelector("textarea")).toBeNull();
});
