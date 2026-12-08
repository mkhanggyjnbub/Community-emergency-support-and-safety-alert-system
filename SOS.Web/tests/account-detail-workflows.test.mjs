// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { afterEach, beforeEach, expect, test, vi } from "vitest";

import { showNotice } from "../js/components/systemDialog.js";
import { init } from "../js/pages/user-detail.js";
import { accountService } from "../js/services/accountService.js";
import { credibilityService } from "../js/services/credibilityService.js";
import { supporterPerformanceService } from "../js/services/supporterPerformanceService.js";

vi.mock("../js/components/accountStatusActions.js", () => ({
  mountAccountStatusActions: vi.fn(),
}));
vi.mock("../js/components/systemDialog.js", () => ({ showNotice: vi.fn() }));
vi.mock("../js/services/accountService.js", () => ({
  accountService: { requireAccess: vi.fn(), getAccountDetail: vi.fn(), updateAccountBasicInfo: vi.fn() },
}));
vi.mock("../js/services/credibilityService.js", () => ({
  credibilityService: {
    fetchCurrentCredibility: vi.fn(), fetchCredibilityHistory: vi.fn(),
    fetchRestoreRequests: vi.fn(),
  },
}));
vi.mock("../js/services/supporterPerformanceService.js", () => ({
  supporterPerformanceService: { getPerformance: vi.fn() },
}));

const account = {
  accountType: "User", id: "account-1", code: "account-1", role: "Customer",
  status: "active", fullName: "Fixture account", email: "fixture@example.test",
  credibilityScore: 78,
};
const byId = id => document.getElementById(id);
const page = readFileSync("pages/user/user-detail.html", "utf8");

beforeEach(() => {
  vi.resetAllMocks();
  window.history.replaceState(null, "", "/pages/user/user-detail.html?id=account-1&type=user");
  document.body.innerHTML = new DOMParser().parseFromString(page, "text/html").body.innerHTML;
  credibilityService.fetchCurrentCredibility.mockResolvedValue({
    credibilityScore: 78, credibilityStatus: "Warning",
  });
  credibilityService.fetchCredibilityHistory.mockResolvedValue({
    items: [], pageNumber: 1, totalPages: 1,
  });
  credibilityService.fetchRestoreRequests.mockResolvedValue({
    items: [], pageNumber: 1, totalPages: 1,
  });
});
afterEach(() => window.dispatchEvent(new Event("pagehide")));

test("Dispatcher can view account history but cannot use administrative account actions", async () => {
  accountService.requireAccess.mockResolvedValue({ role: "Dispatcher", userId: "dispatcher" });
  accountService.getAccountDetail.mockResolvedValue(account);
  await init();
  expect(accountService.getAccountDetail).toHaveBeenCalledWith("account-1", "user");
  expect(byId("fullName").textContent).toBe("Fixture account");
  expect(byId("btnEditProfile").hidden).toBe(true);
  expect(byId("btnDeleteAccount").hidden).toBe(true);
  expect(byId("credibilityHistorySection").style.display).not.toBe("none");
  expect(byId("accountRestoreRequestsLink").hidden).toBe(true);
  expect(credibilityService.fetchCredibilityHistory).toHaveBeenCalledWith(
    expect.objectContaining({ targetUserId: "account-1" }),
  );
  expect(credibilityService.fetchRestoreRequests).not.toHaveBeenCalled();
});

test("Administrator views former Supporter performance and can open the account's restoration queue", async () => {
  accountService.requireAccess.mockResolvedValue({ role: "Administrator", userId: "admin" });
  accountService.getAccountDetail.mockResolvedValue({
    ...account, supportPoints: 27, supporterLifecycle: { supporterStatus: "demoted" },
    ekycStatus: "approved", joinedAt: "2026-01-01T00:00:00Z",
  });
  supporterPerformanceService.getPerformance.mockResolvedValue({
    supportPoints: 27, assignedTasks: 4, completedTasks: 1, cancelledTasks: 1,
    declinedTasks: 1, successRate: 33.3,
  });
  await init();
  expect(byId("btnEditProfile").hidden).toBe(false);
  expect(byId("ekycStatusValue").textContent).toBe("approved");
  expect(byId("statSupportPoints").textContent).toBe("27 / 100");
  expect(byId("statAssigned").textContent).toBe("4");
  const restoreLink = byId("accountRestoreRequestsLink");
  expect(restoreLink.hidden).toBe(false);
  const restoreUrl = new URL(restoreLink.href);
  expect(restoreUrl.pathname).toBe("/pages/credibility/restore-requests.html");
  expect(restoreUrl.searchParams.get("user")).toBe("account-1");
  expect(supporterPerformanceService.getPerformance).toHaveBeenCalledWith("account-1");
  expect(credibilityService.fetchRestoreRequests).not.toHaveBeenCalled();
});

test("account page rejects denied verification before requesting any profile data", async () => {
  accountService.requireAccess.mockRejectedValue(new Error("Access denied"));
  await init();
  expect(byId("loadingIndicator").textContent).toContain("Access denied");
  expect(accountService.getAccountDetail).not.toHaveBeenCalled();
});

test("Administrator can edit a user's name and submits only the trimmed name", async () => {
  accountService.requireAccess.mockResolvedValue({ role: "Administrator", userId: "admin" });
  accountService.getAccountDetail.mockResolvedValue({ ...account, phoneNumber: "0912345678" });
  accountService.updateAccountBasicInfo.mockResolvedValue(true);
  showNotice.mockReturnValue(new Promise(() => {}));
  await init();

  byId("btnEditProfile").click();
  expect(byId("editProfileTitle").textContent).toBe("Edit Name");
  expect(byId("editContactFields").hidden).toBe(true);
  expect(byId("editEmail").disabled).toBe(true);
  expect(byId("editFullName").value).toBe(account.fullName);

  byId("editFullName").value = "  ";
  byId("saveEditProfile").click();
  expect(accountService.updateAccountBasicInfo).not.toHaveBeenCalled();

  byId("editFullName").value = " Nguyễn Minh Anh ";
  byId("saveEditProfile").click();
  await vi.waitFor(() => expect(showNotice).toHaveBeenCalledWith(
    expect.objectContaining({ title: "Name updated", tone: "success" }),
  ));
  expect(accountService.updateAccountBasicInfo).toHaveBeenCalledExactlyOnceWith(
    account.code, "user", { fullName: "Nguyễn Minh Anh" },
  );
});
