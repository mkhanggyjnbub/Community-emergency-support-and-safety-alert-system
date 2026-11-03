import { beforeEach, expect, test, vi } from "vitest";

vi.mock("../js/api/reportApi.js", () => ({ reportApi: {
  getById: vi.fn(), updateStatus: vi.fn(), getCommentReports: vi.fn(),
} }));
vi.mock("../js/api/commentApi.js", () => ({ commentApi: {} }));

import { reportApi } from "../js/api/reportApi.js";
import { commentService } from "../js/services/commentService.js";

beforeEach(() => vi.resetAllMocks());

test("a pending report starts review before submitting a conclusion with the returned snapshot", async () => {
  reportApi.getById.mockResolvedValue({ data: { report: { status: "pending", reviewedAt: null } } });
  reportApi.updateStatus.mockResolvedValueOnce({ data: { status: "reviewing", reviewedAt: "2026-11-01T01:00:00Z" } })
    .mockResolvedValueOnce({ success: true });
  await commentService.reviewReport("id", "valid", "  Confirmed  ");
  expect(reportApi.updateStatus.mock.calls).toEqual([
    ["id", { status: "reviewing", expectedStatus: "pending", expectedReviewedAt: null }],
    ["id", { status: "valid", expectedStatus: "reviewing", expectedReviewedAt: "2026-11-01T01:00:00Z", reviewNote: "Confirmed" }],
  ]);
});

test("an existing review uses its observed timestamp without starting another review", async () => {
  reportApi.getById.mockResolvedValue({ data: { report: { status: "reviewing", reviewedAt: "2026-11-01T00:30:00Z" } } });
  await commentService.reviewReport("id", "invalid", "Not supported");
  expect(reportApi.updateStatus).toHaveBeenCalledExactlyOnceWith("id", {
    status: "invalid", expectedStatus: "reviewing", expectedReviewedAt: "2026-11-01T00:30:00Z", reviewNote: "Not supported",
  });
});

test.each(["valid", "invalid"])("a %s report cannot be silently reopened", async (status) => {
  reportApi.getById.mockResolvedValue({ data: { report: { status } } });
  await expect(commentService.reviewReport("id", "valid", "Reason")).rejects.toThrow("already been updated");
  expect(reportApi.updateStatus).not.toHaveBeenCalled();
});

test.each(["", "   ", "x".repeat(1001)])("invalid notes do not start review", async (note) => {
  await expect(commentService.reviewReport("id", "valid", note)).rejects.toThrow("review notes");
  expect(reportApi.getById).not.toHaveBeenCalled();
  expect(reportApi.updateStatus).not.toHaveBeenCalled();
});

test("a conflict starting review does not submit a conclusion", async () => {
  reportApi.getById.mockResolvedValue({ data: { report: { status: "pending", reviewedAt: null } } });
  reportApi.updateStatus.mockRejectedValue(new Error("Updated by another reviewer"));
  await expect(commentService.reviewReport("id", "valid", "Reason")).rejects.toThrow("another reviewer");
  expect(reportApi.updateStatus).toHaveBeenCalledTimes(1);
});

test("the active comment report queue includes pending and reviewing reports", async () => {
  reportApi.getCommentReports.mockImplementation(async ({ status }) => ({ items: [{ reportId: status }] }));
  expect((await commentService.listPendingReports("comment")).items).toEqual([
    { reportId: "pending" }, { reportId: "reviewing" },
  ]);
});
