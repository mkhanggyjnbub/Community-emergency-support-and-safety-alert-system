// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { beforeEach, expect, test, vi } from "vitest";

import { mountSafetyCircle } from "../js/pages/safetyCirclePage.js";
import { credibilityService } from "../js/services/credibilityService.js";
import { liveLocationSharingService } from "../js/services/liveLocationSharingService.js";
import { safetyCircleService } from "../js/services/safetyCircleService.js";

vi.mock("../js/services/safetyCircleService.js", async importOriginal => {
  const { safetyCircleService: realService } = await importOriginal();
  return { safetyCircleService: {
    ...realService,
    getOverview: vi.fn(),
    getMemberships: vi.fn(),
    previewMemberByCode: vi.fn(),
    addMemberByCode: vi.fn(),
    getJoinPreview: vi.fn(),
    requestToJoin: vi.fn(),
    updateLocationConsent: vi.fn(),
  } };
});
vi.mock("../js/services/credibilityService.js", () => ({
  credibilityService: { getAccess: vi.fn() },
}));
vi.mock("../js/services/liveLocationSharingService.js", () => ({
  liveLocationSharingService: {
    getStatus: vi.fn(), isWatching: vi.fn(), refreshStatus: vi.fn(),
  },
}));

const owner = { userId: "owner", fullName: "Fixture owner" };
const member = { userId: "other", fullName: "Fixture member", status: "accepted" };
const overview = { circleId: "own-circle", owner, members: [] };

beforeEach(() => {
  vi.resetAllMocks();
  localStorage.clear();
  window.matchMedia = () => ({ matches: false, addEventListener() {} });
  HTMLDialogElement.prototype.showModal ??= function () {
    this.setAttribute("open", "");
  };
  HTMLDialogElement.prototype.close ??= function () {
    this.removeAttribute("open");
    this.dispatchEvent(new Event("close"));
  };
  credibilityService.getAccess.mockResolvedValue({
    score: 90,
    features: [{ featureCode: "SAFETY_CIRCLE_MANAGE", isAllowed: true }],
  });
  liveLocationSharingService.getStatus.mockReturnValue({ active: false });
  liveLocationSharingService.refreshStatus.mockResolvedValue({ active: false });
  safetyCircleService.getOverview.mockResolvedValue(overview);
  safetyCircleService.getMemberships.mockResolvedValue([]);
});

function openPage() {
  const page = readFileSync("pages/safety-circle/safety-circle.html", "utf8");
  document.body.innerHTML = new DOMParser().parseFromString(page, "text/html").body.innerHTML;
  const root = document.querySelector("main");
  mountSafetyCircle(root, { userId: owner.userId, role: "Customer" });
  return root;
}

async function openCodeDialog(root, mode) {
  root.querySelector(mode === "add" ? "[data-add-member]" : "[data-join-circle]").click();
  return vi.waitFor(() => {
    const dialog = document.querySelector(".modal--safety-circle-code[open]");
    expect(dialog).not.toBeNull();
    return dialog;
  });
}

function buttonByText(root, label) {
  const button = Array.from(root.querySelectorAll("button"))
    .find(control => control.textContent.trim() === label);
  expect(button).toBeDefined();
  return button;
}

test("previewing a connection code leaves membership untouched until confirmation", async () => {
  safetyCircleService.getOverview
    .mockResolvedValueOnce(overview)
    .mockResolvedValue({ ...overview, members: [member] });
  safetyCircleService.previewMemberByCode.mockResolvedValue({
    ...member, connectionCode: "verified-code",
  });
  safetyCircleService.addMemberByCode.mockResolvedValue(member);
  const root = openPage();
  const dialog = await openCodeDialog(root, "add");
  const code = dialog.querySelector("input");
  const submit = () => dialog.querySelector("form")
    .dispatchEvent(new Event("submit", { cancelable: true }));
  submit();
  expect(dialog.querySelector("[role='alert']").textContent).toContain("Enter a Profile connection code");
  code.value = "  preview-code ";
  submit();

  await vi.waitFor(() => expect(dialog.querySelector(".safety-circle__join-preview").hidden).toBe(false));
  expect(safetyCircleService.previewMemberByCode).toHaveBeenCalledWith("preview-code");
  expect(safetyCircleService.addMemberByCode).not.toHaveBeenCalled();
  buttonByText(dialog, "Add to my Safety Circle").click();
  await vi.waitFor(() => expect(root.querySelector("[data-people]").textContent).toContain(member.fullName));
  expect(safetyCircleService.addMemberByCode).toHaveBeenCalledWith("verified-code");
  expect(safetyCircleService.getOverview).toHaveBeenCalledTimes(2);
});

test("accepted memberships can change circle consent while invited memberships see a summary", async () => {
  safetyCircleService.getMemberships.mockResolvedValue([
    { circleId: "joined", status: "accepted", ownerName: "Accepted owner", members: [member] },
    { circleId: "invited", status: "invited", ownerName: "Invited owner" },
  ]);
  safetyCircleService.updateLocationConsent.mockResolvedValue({ locationSharingConsent: true });
  const root = openPage();
  await vi.waitFor(() => expect(root.querySelectorAll(".safety-circle__joined-card")).toHaveLength(2));
  const [accepted, invited] = root.querySelectorAll(".safety-circle__joined-card");
  accepted.querySelector(".safety-circle__joined-toggle").click();
  invited.querySelector(".safety-circle__joined-toggle").click();
  expect(invited.textContent).toContain("Waiting for approval");
  expect(invited.querySelector("[role='switch']")).toBeNull();

  const consent = Array.from(accepted.querySelectorAll("label"))
    .find(label => label.textContent.includes("Share my location")).querySelector("input");
  expect(consent.checked).toBe(false);
  consent.click();
  await vi.waitFor(() => expect(root.querySelector("[data-feedback]").textContent)
    .toContain("may see your live location"));
  expect(safetyCircleService.updateLocationConsent).toHaveBeenCalledWith("joined", true);
});
