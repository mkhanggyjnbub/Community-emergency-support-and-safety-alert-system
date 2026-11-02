// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from "vitest";
vi.mock("../js/services/reportService.js", () => ({ reportService: { submit: vi.fn() } }));
import { reportService } from "../js/services/reportService.js";
import { createReportButton, openReportForm } from "../js/components/reportForm.js";
beforeEach(() => {
  vi.clearAllMocks();
  HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  HTMLDialogElement.prototype.close = function () { this.dispatchEvent(new Event("close")); };
});
afterEach(() => document.body.replaceChildren());
const target = { targetType: "checkpoint", targetId: "id", name: "Điểm hỗ trợ" };
test("only application users can open the report entry point", () => {
  expect(createReportButton(target, { role: "Administrator", loginType: "STAFF" })).toBeNull();
  expect(createReportButton(target, { role: "Customer", loginType: "USER" })).not.toBeNull();
});
test("comment reports omit the photo field and submit a null image", async () => {
  reportService.submit.mockResolvedValue({ reportId: "report" });
  const dialog = openReportForm({ ...target, targetType: "comment" });
  expect(dialog.querySelector('input[type="file"]')).toBeNull();
  dialog.querySelector("textarea").value = "Reason";
  dialog.querySelector("form").dispatchEvent(new Event("submit", { cancelable: true }));
  await vi.waitFor(() => expect(dialog.textContent).toContain("pending review"));
  expect(reportService.submit).toHaveBeenCalledWith(expect.objectContaining({ image: null, reason: "Reason" }));
});
test("a rejected request preserves the reason and allows retry without duplicate requests", async () => {
  let reject;
  reportService.submit.mockReturnValue(new Promise((_, fail) => { reject = fail; }));
  const dialog = openReportForm(target);
  const form = dialog.querySelector("form");
  dialog.querySelector("textarea").value = "Wrong location";
  form.dispatchEvent(new Event("submit", { cancelable: true }));
  form.dispatchEvent(new Event("submit", { cancelable: true }));
  expect(reportService.submit).toHaveBeenCalledTimes(1);
  reject(new Error("You already have an active report for this item."));
  await vi.waitFor(() => expect(dialog.textContent).toContain("already have an active report"));
  expect(dialog.querySelector("textarea").value).toBe("Wrong location");
  expect(dialog.querySelector('[type="submit"]').disabled).toBe(false);
});

test("photo reports expose a real camera and no file picker; unavailable camera shows an error", async () => {
  const dialog = openReportForm(target);
  expect(dialog.querySelector('input[type="file"]')).toBeNull();
  dialog.querySelector(".report-form__camera").click();
  await vi.waitFor(() => expect(dialog.textContent).toContain("Camera access is unavailable"));
});
test("closing the form stops camera tracks", async () => {
  const stop = vi.fn();
  const stream = { getTracks: () => [{ stop }] };
  Object.defineProperty(navigator, "mediaDevices", { configurable: true, value: { getUserMedia: vi.fn(async () => stream) } });
  vi.spyOn(HTMLMediaElement.prototype, "play").mockResolvedValue();
  const dialog = openReportForm(target);
  dialog.querySelector(".report-form__camera").click();
  await vi.waitFor(() => expect(dialog.querySelector("video").hidden).toBe(false));
  dialog.close();
  expect(stop).toHaveBeenCalledOnce();
  delete navigator.mediaDevices;
  vi.restoreAllMocks();
});
