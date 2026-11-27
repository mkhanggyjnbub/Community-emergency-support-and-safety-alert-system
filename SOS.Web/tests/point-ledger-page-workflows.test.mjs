// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { afterEach, beforeEach, expect, test, vi } from "vitest";

import { mountProfileCredibility } from "../js/pages/profileCredibilityPage.js";
import { mountProfileSupportPoints } from "../js/pages/profileSupportPointsPage.js";
import { credibilityService } from "../js/services/credibilityService.js";
import { supporterPerformanceService } from "../js/services/supporterPerformanceService.js";

vi.mock("../js/services/credibilityService.js", () => ({
  credibilityService: {
    getCurrent: vi.fn(), getCheckInStatus: vi.fn(), checkIn: vi.fn(), getAccess: vi.fn(),
    getHistory: vi.fn(), requestRestore: vi.fn(),
  },
}));
vi.mock("../js/services/supporterPerformanceService.js", () => ({
  supporterPerformanceService: {
    getPoints: vi.fn(), getPerformance: vi.fn(), getHistory: vi.fn(), requestRestore: vi.fn(),
  },
}));

beforeEach(() => {
  vi.resetAllMocks();
  HTMLDialogElement.prototype.showModal ??= function () {
    this.setAttribute("open", "");
  };
  HTMLDialogElement.prototype.close ??= function () {
    this.removeAttribute("open");
    this.dispatchEvent(new Event("close"));
  };
});
afterEach(() => window.dispatchEvent(new Event("pagehide")));

function load(name) {
  const markup = readFileSync(`pages/profile/${name}.html`, "utf8");
  document.body.innerHTML = new DOMParser().parseFromString(markup, "text/html").body.innerHTML;
}

test("daily credibility reward refreshes the displayed score and locks the check-in button", async () => {
  load("credibility_management");
  credibilityService.getCurrent
    .mockResolvedValueOnce({ userType: "Customer", credibilityScore: 81, credibilityStatus: "Good" })
    .mockResolvedValue({ userType: "Customer", credibilityScore: 89, credibilityStatus: "Good" });
  credibilityService.getCheckInStatus.mockResolvedValue({
    currentStreak: 6, daysUntilReward: 1, nextRewardPoints: 8, credibilityScore: 81,
  });
  credibilityService.checkIn.mockResolvedValue({
    checkedInToday: true, currentStreak: 7, rewardPoints: 8, credibilityScore: 89,
  });
  credibilityService.getAccess.mockResolvedValue({
    score: 89, level: "Good", features: [
      { featureCode: "COMMENT_CREATE", accessMode: "LIMIT", isAllowed: true,
        maxUsage: 4, remainingUsage: 2, windowMinutes: 10 },
    ],
  });

  await mountProfileCredibility();
  const checkIn = document.getElementById("credibilityCheckInButton");
  await vi.waitFor(() => expect(document.getElementById("currentCredibilityScore").textContent).toBe("81"));
  expect(document.getElementById("credibilityCheckInStatus").textContent).toContain("1 day to +8");
  checkIn.click();
  await vi.waitFor(() => expect(document.getElementById("currentCredibilityScore").textContent).toBe("89"));
  expect(checkIn.disabled).toBe(true);
  expect(checkIn.textContent).toBe("Checked in today");
  expect(document.getElementById("credibilityCheckInStatus").textContent).toContain("+8 credibility points");
  checkIn.click();
  expect(credibilityService.checkIn).toHaveBeenCalledOnce();
});

test("former Supporter can view their ledger and request restoration for an eligible deduction", async () => {
  load("support_point_management");
  credibilityService.getCurrent.mockResolvedValue({ userType: "Customer", supportPoints: 25 });
  supporterPerformanceService.getPoints.mockResolvedValue({
    supportPoints: 25,
    lifecycle: {
      supporterStatus: "demoted", statusLabel: "Demoted",
      events: [{ eventType: "demoted", toSupporterStatus: "demoted",
        effectiveAt: "2026-11-26T02:00:00Z", reason: "Points below threshold" }],
    },
  });
  supporterPerformanceService.getPerformance.mockResolvedValue({
    assignedTasks: 4, completedTasks: 1, declinedTasks: 1, cancelledTasks: 1,
    successRate: 33.3, averageResponseSeconds: 135,
  });
  const deduction = {
    supportPointHistoryId: "deduction-1", reason: "Case review", pointDelta: -7,
    balanceAfter: 25, createdAt: "2026-11-26T02:00:00Z",
  };
  supporterPerformanceService.getHistory.mockResolvedValue({
    items: [deduction, {
      ...deduction, supportPointHistoryId: "deduction-2", reason: "Already reviewed",
      restoreRequestStatus: "approved",
    }], pageNumber: 1, totalPages: 1,
  });
  supporterPerformanceService.requestRestore.mockResolvedValue({});
  await mountProfileSupportPoints();
  await vi.waitFor(() => expect(document.getElementById("currentSupportPointsValue").textContent)
    .toBe("25 / 100"));
  expect(document.getElementById("supporterLifecycleTimeline").textContent)
    .toContain("Points below threshold");

  document.getElementById("supportTabPerformance").click();
  await vi.waitFor(() => expect(document.getElementById("performanceSuccess").textContent).toBe("33.3%"));
  expect(document.getElementById("performanceResponse").textContent).toBe("2m 15s");
  document.getElementById("supportTabHistory").click();
  await vi.waitFor(() => expect(document.getElementById("supportPointHistoryBody").textContent)
    .toContain("Case review"));
  document.getElementById("supportTabRestore").click();
  const table = document.getElementById("profileSupportPointRestoreBody");
  await vi.waitFor(() => expect(table.querySelectorAll("button")).toHaveLength(2));
  const [open, reviewed] = table.querySelectorAll("button");
  expect(reviewed.disabled).toBe(true);
  open.click();
  document.getElementById("supportPointRestoreContent").value = "Please check the assigned incident.";
  document.getElementById("supportPointRestoreForm")
    .dispatchEvent(new Event("submit", { cancelable: true }));
  await vi.waitFor(() => expect(supporterPerformanceService.requestRestore).toHaveBeenCalledWith(
    "deduction-1", "Please check the assigned incident.",
  ));
  expect(document.getElementById("supportPointRestoreDialog").open).toBe(false);
});
