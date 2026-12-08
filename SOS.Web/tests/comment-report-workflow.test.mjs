import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "a pending report submits its conclusion directly with the observed snapshot": "[UT536-03] ReviewReport_APendingReportSubmitsItsConclusionDirectlyWithTheObservedSnapshot_APendingReportSubmitsItsConclusionDirectlyWithTheObservedSnapshot",
  "an existing review uses its observed timestamp without starting another review": "[UT536-05] ReviewReport_AnExistingReviewUsesItsObservedTimestampWithoutStartingAnotherReview_AnExistingReviewUsesItsObservedTimestampWithoutStartingAnotherReview",
  "a valid report cannot be silently reopened": "[UT536-04] ReviewReport_AValidReportCannotBeSilentlyReopened_AValidReportCannotBeSilentlyReopened",
  "a invalid report cannot be silently reopened": "[UT536-02] ReviewReport_AInvalidReportCannotBeSilentlyReopened_AInvalidReportCannotBeSilentlyReopened",
  "a conflict starting review does not submit a conclusion": "[UT536-01] ReviewReport_AConflictStartingReviewDoesNotSubmitAConclusion_AConflictStartingReviewDoesNotSubmitAConclusion",
  "the active comment report queue includes pending and reviewing reports": "[UT535-01] ListPendingReports_TheActiveCommentReportQueueIncludesPendingAndReviewingReports_TheActiveCommentReportQueueIncludesPendingAndReviewingReports"
};

import { beforeEach, expect, test, vi } from "vitest";

vi.mock("../js/api/reportApi.js", () => ({ reportApi: {
  getById: vi.fn(), updateStatus: vi.fn(), getCommentReports: vi.fn(),
} }));
vi.mock("../js/api/commentApi.js", () => ({ commentApi: {} }));

import { reportApi } from "../js/api/reportApi.js";
import { commentService } from "../js/services/commentService.js";

beforeEach(() => vi.resetAllMocks());

test(reportCaseTitle("a pending report submits its conclusion directly with the observed snapshot", reportTitles), async () => {
  reportApi.getById.mockResolvedValue({ data: { report: { status: "pending", reviewedAt: null } } });
  reportApi.updateStatus.mockResolvedValueOnce({ success: true });
  await commentService.reviewReport("id", "valid", "  Confirmed  ");
  expect(reportApi.updateStatus).toHaveBeenCalledExactlyOnceWith("id", {
    status: "valid", expectedStatus: "pending", expectedReviewedAt: null, reviewNote: "Confirmed",
  });
});
test(reportCaseTitle("an existing review uses its observed timestamp without starting another review", reportTitles), async () => {
  reportApi.getById.mockResolvedValue({ data: { report: { status: "reviewing", reviewedAt: "2026-11-01T00:30:00Z" } } });
  await commentService.reviewReport("id", "invalid", "Not supported");
  expect(reportApi.updateStatus).toHaveBeenCalledExactlyOnceWith("id", {
    status: "invalid", expectedStatus: "reviewing", expectedReviewedAt: "2026-11-01T00:30:00Z", reviewNote: "Not supported",
  });
});

reportEach(test, reportTitles, ["valid", "invalid"])("a %s report cannot be silently reopened", async (status) => {
  reportApi.getById.mockResolvedValue({ data: { report: { status } } });
  await expect(commentService.reviewReport("id", "valid", "Reason")).rejects.toThrow("already been updated");
  expect(reportApi.updateStatus).not.toHaveBeenCalled();
});

reportEach(test, reportTitles, [
  ["[UT536-06] ReviewReport_EmptyNote_RejectsBeforeLookup", ""],
  ["[UT536-07] ReviewReport_WhitespaceNote_RejectsBeforeLookup", "   "],
  ["[UT536-08] ReviewReport_NoteAboveLimit_RejectsBeforeLookup", "x".repeat(1001)],
])("%s", async (_title, note) => {
  await expect(commentService.reviewReport("id", "valid", note)).rejects.toThrow("review notes");
  expect(reportApi.getById).not.toHaveBeenCalled();
  expect(reportApi.updateStatus).not.toHaveBeenCalled();
});

test(reportCaseTitle("a conflict starting review does not submit a conclusion", reportTitles), async () => {
  reportApi.getById.mockResolvedValue({ data: { report: { status: "pending", reviewedAt: null } } });
  reportApi.updateStatus.mockRejectedValue(new Error("Updated by another reviewer"));
  await expect(commentService.reviewReport("id", "valid", "Reason")).rejects.toThrow("another reviewer");
  expect(reportApi.updateStatus).toHaveBeenCalledTimes(1);
});

test(reportCaseTitle("the active comment report queue includes pending and reviewing reports", reportTitles), async () => {
  reportApi.getCommentReports.mockImplementation(async ({ status }) => ({ items: [{ reportId: status }] }));
  expect((await commentService.listPendingReports("comment")).items).toEqual([
    { reportId: "pending" }, { reportId: "reviewing" },
  ]);
});
