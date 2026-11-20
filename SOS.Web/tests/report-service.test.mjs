import { beforeEach, expect, test, vi } from "vitest";
vi.mock("../js/api/reportApi.js?v=20261119.2", () => ({ reportApi: { submit: vi.fn(), updateStatus: vi.fn() } }));
vi.mock("../js/services/authService.js", () => ({ authService: { getSession: vi.fn() } }));
import { authService } from "../js/services/authService.js";
vi.mock("../js/services/violationBehaviorService.js", () => ({ violationBehaviorService: { list: vi.fn() } }));
import { violationBehaviorService } from "../js/services/violationBehaviorService.js";
import { reportApi } from "../js/api/reportApi.js?v=20261119.2";
import { reportService } from "../js/services/reportService.js";
beforeEach(() => vi.clearAllMocks());
test("reason-only submission omits image and sends multipart data", async () => {
  reportApi.submit.mockResolvedValue({ success: true, data: { reportId: "r" } });
  await reportService.submit({ targetType: "comment", targetId: "id", behaviorId: "b1", reason: "  Reason  " });
  const form = reportApi.submit.mock.calls[0][0];
  expect(form.get("reason")).toBe("Reason"); expect(form.get("behaviorId")).toBe("b1"); expect(form.has("image")).toBe(false);
});
test("invalid photos and whitespace reasons never reach the API", async () => {
  await expect(reportService.submit({ targetType: "checkpoint", targetId: "id", behaviorId: "b1", reason: " " })).rejects.toThrow("reason");
  await expect(reportService.submit({ targetType: "checkpoint", targetId: "id", behaviorId: "b1", reason: "Reason", image: { type: "text/plain", size: 10 } })).rejects.toThrow("JPG");
  expect(reportApi.submit).not.toHaveBeenCalled();
});

test.each(["pending", "reviewing"])("%s updates conclude directly with optimistic concurrency and a note", async (status) => {
  const snapshot = { reportId: 'r1', status, reviewedAt: '2026-11-02T00:00:00Z' };
  await expect(reportService.updateStatus(snapshot, 'valid', ' ')).rejects.toThrow('review note');
  expect(reportApi.updateStatus).not.toHaveBeenCalled();
  reportApi.updateStatus.mockResolvedValue({ success: true, data: { status: 'valid' } });
  await reportService.updateStatus(snapshot, 'valid', ' Evidence checked ');
  expect(reportApi.updateStatus).toHaveBeenCalledWith('r1', { status: 'valid', expectedStatus: status, expectedReviewedAt: snapshot.reviewedAt, reviewNote: 'Evidence checked' });
});

test("report management accepts the three staff roles only", async () => {
  authService.getSession.mockResolvedValue({ role: 'Dispatcher', loginType: 'STAFF' });
  await expect(reportService.requireAccess()).resolves.toMatchObject({ role: 'Dispatcher' });
  authService.getSession.mockResolvedValue({ role: 'Administrator', loginType: 'USER' });
  await expect(reportService.requireAccess()).rejects.toMatchObject({ status: 403 });
  authService.getSession.mockResolvedValue({ role: 'Administrator', loginType: 'STAFF' });
  await expect(reportService.requireAccess()).resolves.toMatchObject({ role: 'Administrator' });
});

test("active behavior catalog loads every page and omits inactive entries", async () => {
  violationBehaviorService.list.mockResolvedValueOnce({ totalPages: 2, items: [{ behaviorId: 'b1', behaviorName: 'One', isActive: true }] })
    .mockResolvedValueOnce({ totalPages: 2, items: [{ behaviorId: 'b2', behaviorName: 'Two', isActive: true }, { behaviorId: 'b3', behaviorName: 'Disabled', isActive: false }] });
  expect((await reportService.getBehaviors()).map(b => b.behaviorId)).toEqual(['b1', 'b2']);
  expect(violationBehaviorService.list).toHaveBeenNthCalledWith(2, { isActive: true, pageNumber: 2, pageSize: 100 });
});
test("submission cannot omit the violation behavior", async () => {
  await expect(reportService.submit({ targetType: 'comment', targetId: 'id', reason: 'Reason' })).rejects.toThrow('Select a violation behavior');
  expect(reportApi.submit).not.toHaveBeenCalled();
});
