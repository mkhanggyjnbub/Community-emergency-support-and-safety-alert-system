// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from "vitest";
vi.mock("../js/services/reportService.js", () => ({ reportService: { submit: vi.fn(), getBehaviors: vi.fn() } }));
import { reportService } from "../js/services/reportService.js";
import { createReportButton, openReportForm } from "../js/components/reportForm.js";
beforeEach(() => {
  vi.clearAllMocks();
  reportService.getBehaviors.mockResolvedValue([{ behaviorId: "b1", behaviorName: "False information", description: "Incorrect information", isActive: true }]);
  HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  HTMLDialogElement.prototype.close = function () { this.dispatchEvent(new Event("close")); };
});
afterEach(() => document.body.replaceChildren());
const target = { targetType: "checkpoint", targetId: "id", name: "Điểm hỗ trợ" };
async function selectBehavior(dialog) {
  await vi.waitFor(() => expect(dialog.querySelector("select").disabled).toBe(false));
  dialog.querySelector("select").value = "b1"; dialog.querySelector("select").dispatchEvent(new Event("change"));
}
test("only application users can open the report entry point", () => {
  expect(createReportButton(target, { role: "Administrator", loginType: "STAFF" })).toBeNull();
  expect(createReportButton(target, { role: "Customer", loginType: "USER" })).not.toBeNull();
});
test("comment reports omit the photo field and submit a null image", async () => {
  reportService.submit.mockResolvedValue({ reportId: "report" });
  const dialog = openReportForm({ ...target, targetType: "comment" });
  await selectBehavior(dialog);
  expect(dialog.querySelector('input[type="file"]')).toBeNull();
  dialog.querySelector("textarea").value = "Reason";
  dialog.querySelector("form").dispatchEvent(new Event("submit", { cancelable: true }));
  await vi.waitFor(() => expect(dialog.textContent).toContain("pending review"));
  expect(reportService.submit).toHaveBeenCalledWith(expect.objectContaining({ image: null, reason: "Reason" }));
});

test.each(["valid", "invalid"])("a returned %s status is shown as a review outcome", async (status) => {
  reportService.submit.mockResolvedValue({ reportId: "report", status });
  const dialog = openReportForm(target);
  await selectBehavior(dialog);
  dialog.querySelector("textarea").value = "Reason";
  dialog.querySelector("form").dispatchEvent(new Event("submit", { cancelable: true }));
  await vi.waitFor(() => expect(dialog.textContent).toContain(`reviewed and marked ${status}`));
  expect(dialog.textContent).not.toContain("pending review");
});
test("a rejected request preserves the reason and allows retry without duplicate requests", async () => {
  let reject;
  reportService.submit.mockReturnValue(new Promise((_, fail) => { reject = fail; }));
  const dialog = openReportForm(target);
  await selectBehavior(dialog);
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
  await selectBehavior(dialog);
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
  await selectBehavior(dialog);
  dialog.querySelector(".report-form__camera").click();
  await vi.waitFor(() => expect(dialog.querySelector("video").hidden).toBe(false));
  dialog.close();
  expect(stop).toHaveBeenCalledOnce();
  delete navigator.mediaDevices;
  vi.restoreAllMocks();
});

test("behavior selection is required before entering a reason or submitting", async () => {
  const dialog = openReportForm(target);
  expect(dialog.querySelector("textarea").disabled).toBe(true);
  expect(dialog.querySelector('[type="submit"]').disabled).toBe(true);
  await selectBehavior(dialog);
  expect(dialog.querySelector("textarea").disabled).toBe(false);
  expect(dialog.querySelector("textarea").maxLength).toBe(1000 - "False information".length - 3);
  expect(dialog.textContent).toContain("Incorrect information");
});
test("a failed behavior load keeps submission blocked and offers retry", async () => {
  reportService.getBehaviors.mockRejectedValueOnce(new Error("Offline"));
  const dialog = openReportForm(target);
  await vi.waitFor(() => expect(dialog.textContent).toContain("Could not load violation behaviors"));
  expect(dialog.querySelector('[type="submit"]').disabled).toBe(true);
  expect(dialog.querySelector('.report-form__retry').hidden).toBe(false);
  dialog.querySelector('.report-form__retry').click();
  await selectBehavior(dialog);
  expect(dialog.querySelector('[type="submit"]').disabled).toBe(false);
});
