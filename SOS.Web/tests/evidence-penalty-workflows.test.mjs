// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { beforeEach, expect, test, vi } from "vitest";

import { mountEvidencePage } from "../js/pages/evidencePage.js";
import { mountPenaltyPage } from "../js/pages/penaltyPage.js";
import { evidenceService } from "../js/services/evidenceService.js";
import { penaltyService } from "../js/services/penaltyService.js";
import { violationBehaviorService } from "../js/services/violationBehaviorService.js";

vi.mock("../js/services/evidenceService.js", () => ({
  evidenceService: {
    getAccess: vi.fn(), getAll: vi.fn(), verifyPin: vi.fn(), getDetail: vi.fn(),
    createPin: vi.fn(),
  },
}));
vi.mock("../js/services/penaltyService.js", () => ({
  penaltyService: { list: vi.fn(), create: vi.fn(), update: vi.fn(), delete: vi.fn() },
}));
vi.mock("../js/services/violationBehaviorService.js", () => ({
  violationBehaviorService: { list: vi.fn() },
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

function load(path) {
  const markup = readFileSync(`pages/${path}.html`, "utf8");
  document.body.innerHTML = new DOMParser().parseFromString(markup, "text/html").body.innerHTML;
  return document.querySelector("main");
}

function submit(form) {
  form.dispatchEvent(new Event("submit", { cancelable: true }));
}

const evidence = {
  evidenceGroupId: "group-1",
  evidenceTitle: "Flood evidence",
  description: "Damage near the bridge",
  versionNumber: 2,
  versionStatus: "active",
  sourceType: "SOS",
  createdAt: "2026-11-26T02:00:00Z",
  attachments: [],
};

test("owner Evidence metadata is searchable and detail opens only after PIN verification", async () => {
  const root = load("evidence/evidence");
  evidenceService.getAccess.mockResolvedValue({ hasPin: true, isEnabled: true });
  evidenceService.getAll.mockResolvedValue([evidence]);
  evidenceService.verifyPin.mockRejectedValueOnce({ status: 401 }).mockResolvedValueOnce({});
  evidenceService.getDetail.mockResolvedValue({
    activeVersion: evidence,
    versionHistory: [{ ...evidence, versionNumber: 1, versionStatus: "superseded" }],
  });
  mountEvidencePage(root, { userId: "owner-1" });

  const list = root.querySelector("[data-list]");
  await vi.waitFor(() => expect(list.textContent).toContain(evidence.evidenceTitle));
  expect(evidenceService.getAll).toHaveBeenCalledWith("owner-1");
  expect(evidenceService.getDetail).not.toHaveBeenCalled();
  const search = root.querySelector("[data-search]");
  search.value = "unrelated keyword";
  search.dispatchEvent(new Event("input"));
  expect(root.querySelector("[data-empty]").textContent).toContain("No Evidence found");
  search.value = "  BRIDGE ";
  search.dispatchEvent(new Event("input"));
  expect(list.textContent).toContain(evidence.evidenceTitle);

  list.querySelector(".evidence__row-action").click();
  const pin = document.querySelector("[data-pin-dialog]");
  expect(pin.open).toBe(true);
  const form = pin.querySelector("form");
  form.elements.pin.value = "111111";
  submit(form);
  await vi.waitFor(() => expect(pin.querySelector("[data-dialog-error]").textContent).toContain("incorrect"));
  expect(evidenceService.getDetail).not.toHaveBeenCalled();

  form.elements.pin.value = "012345";
  submit(form);
  const detail = document.querySelector("[data-detail-dialog]");
  await vi.waitFor(() => expect(detail.open).toBe(true));
  expect(evidenceService.getDetail).toHaveBeenCalledWith("owner-1", "group-1", "012345");
  expect(detail.querySelector("[data-version-list]").textContent).toContain("Version 1");
  detail.close();
});

test("Evidence without a PIN blocks detail until the owner creates protection", async () => {
  const root = load("evidence/evidence");
  evidenceService.getAccess.mockResolvedValue({ hasPin: false, isEnabled: false });
  evidenceService.getAll.mockResolvedValue([evidence]);
  evidenceService.createPin.mockResolvedValue({ hasPin: true, isEnabled: true });
  mountEvidencePage(root, { userId: "owner-2" });
  await vi.waitFor(() => expect(root.querySelector("[data-access-title]").textContent)
    .toContain("does not have a protection PIN"));
  root.querySelector(".evidence__row-action").click();
  await vi.waitFor(() => expect(root.querySelector("[data-error-message]").textContent)
    .toContain("does not have a PIN"));
  expect(evidenceService.getDetail).not.toHaveBeenCalled();
  root.querySelector("[data-pin-manage]").click();
  const form = document.querySelector("[data-pin-manage-form]");
  form.elements.newPin.value = "123456";
  form.elements.confirmPin.value = "123456";
  submit(form);
  await vi.waitFor(() => expect(root.querySelector("[data-access-title]").textContent)
    .toContain("protected mode"));
  expect(evidenceService.createPin).toHaveBeenCalledWith("owner-2", "123456", "123456");
});

const behavior = {
  behaviorId: "customer-behavior",
  behaviorCode: "CUSTOMER_FALSE_ALERT",
  behaviorName: "False alert",
  isActive: true,
  targetActorType: "CUSTOMER",
};
const penalty = {
  ...behavior,
  penaltyId: "penalty-1",
  penaltyName: "Community alert penalty",
  credibilityDeduction: 10,
  supportPointDeduction: 0,
  suspensionMinutes: 90,
};

test("penalty editor disables Support Point deductions for Customers and refreshes after deletion", async () => {
  const root = load("admin/penalties");
  let catalog = [penalty];
  violationBehaviorService.list.mockResolvedValue({ items: [behavior] });
  penaltyService.list.mockImplementation(async () => ({
    items: catalog, pageNumber: 1, totalPages: 1, totalItems: catalog.length,
  }));
  penaltyService.update.mockResolvedValue({});
  penaltyService.delete.mockImplementation(async () => {
    catalog = [{ ...penalty, isActive: false }];
    return { action: "deactivated" };
  });
  mountPenaltyPage(root);
  const table = root.querySelector("[data-penalty-rows]");
  const action = (name) => Array.from(table.querySelectorAll("button"))
    .find(button => button.textContent === name);
  await vi.waitFor(() => expect(action("Edit")).toBeDefined());
  action("Edit").click();
  const form = root.querySelector("[data-editor-form]");
  expect(form.elements.behaviorId.value).toBe(behavior.behaviorId);
  expect(form.elements.supportPointDeduction.disabled).toBe(true);
  expect(form.elements.supportPointDeduction.value).toBe("0");
  form.elements.penaltyName.value = "Updated alert penalty";
  submit(form);
  await vi.waitFor(() => expect(penaltyService.update).toHaveBeenCalledWith(
    penalty.penaltyId, expect.objectContaining({
      penaltyName: "Updated alert penalty",
      supportPointDeduction: "0",
    }),
  ));
  await vi.waitFor(() => expect(root.querySelector("[data-editor]").open).toBe(false));
  action("Delete").click();
  root.querySelector("[data-confirm-delete]").click();
  await vi.waitFor(() => expect(table.textContent).toContain("Inactive"));
  expect(penaltyService.delete).toHaveBeenCalledWith(penalty.penaltyId);
  expect(root.querySelector("[data-feedback]").textContent).toContain("preserve violation history");
});
