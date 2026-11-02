import { beforeEach, expect, test, vi } from "vitest";
vi.mock("../js/api/reportApi.js", () => ({ reportApi: { submit: vi.fn() } }));
import { reportApi } from "../js/api/reportApi.js";
import { reportService } from "../js/services/reportService.js";
beforeEach(() => vi.clearAllMocks());
test("reason-only submission omits image and sends multipart data", async () => {
  reportApi.submit.mockResolvedValue({ success: true, data: { reportId: "r" } });
  await reportService.submit({ targetType: "comment", targetId: "id", reason: "  Reason  " });
  const form = reportApi.submit.mock.calls[0][0];
  expect(form.get("reason")).toBe("Reason"); expect(form.has("image")).toBe(false);
});
test("invalid photos and whitespace reasons never reach the API", async () => {
  await expect(reportService.submit({ targetType: "checkpoint", targetId: "id", reason: " " })).rejects.toThrow("reason");
  await expect(reportService.submit({ targetType: "checkpoint", targetId: "id", reason: "Reason", image: { type: "text/plain", size: 10 } })).rejects.toThrow("JPG");
  expect(reportApi.submit).not.toHaveBeenCalled();
});
