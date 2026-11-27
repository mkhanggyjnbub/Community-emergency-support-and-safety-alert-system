// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { afterEach, beforeEach, expect, test, vi } from "vitest";

import { confirmAction, showToast } from "../js/components/systemDialog.js";
import { mountNotificationPage } from "../js/pages/notificationPage.js";
import { mountRescueManagementPage } from "../js/pages/rescueManagementPage.js";
import { credibilityService } from "../js/services/credibilityService.js";
import { notificationService } from "../js/services/notificationService.js";

vi.mock("../js/components/systemDialog.js", () => ({
  confirmAction: vi.fn(),
  showNotice: vi.fn(),
  showToast: vi.fn(),
}));
vi.mock("../js/services/credibilityService.js", () => ({
  credibilityService: { getAccess: vi.fn() },
}));
vi.mock("../js/services/notificationService.js", () => ({
  notificationService: {
    listNotifications: vi.fn(),
    searchReceivedNotifications: vi.fn(),
    searchCreatedNotifications: vi.fn(),
    getNotificationDetail: vi.fn(),
    getCreatedNotification: vi.fn(),
    deleteNotification: vi.fn(),
    deleteCreatedNotification: vi.fn(),
  },
}));

function loadPage(path) {
  const markup = readFileSync(`pages/${path}.html`, "utf8");
  document.body.innerHTML = new DOMParser().parseFromString(markup, "text/html").body.innerHTML;
  return document.querySelector("main");
}

function paged(items) {
  return { items, page: 1, totalPages: 1, totalCount: items.length };
}

const received = {
  notificationId: "notice-1",
  title: "Shelter update",
  summary: "Open now",
  content: "The north entrance is open.",
  senderName: "Dispatcher fixture",
  senderRole: "Dispatcher",
  notificationType: "normal",
  receivedAt: "2026-11-26T02:00:00Z",
  isRead: false,
};
const created = {
  ...received,
  notificationId: "notice-2",
  sendingType: "immediate",
  lifecycleStatus: "sent",
  targetAudiences: ["Customer"],
  recipientCount: 2,
  createdAt: received.receivedAt,
};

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

test("inbox paginates results, marks a notification read on opening, and removes only that row", async () => {
  const root = loadPage("notification/notification");
  const other = { ...received, notificationId: "notice-12", title: "Unrelated notice" };
  const inbox = [
    received,
    ...Array.from({ length: 10 }, (_, i) => ({
      ...received,
      notificationId: `older-${i}`,
      title: `Older update ${i + 1}`,
      isRead: true,
    })),
    other,
  ];
  notificationService.listNotifications.mockResolvedValue(inbox);
  notificationService.getNotificationDetail.mockResolvedValue({ ...received, isRead: true });
  notificationService.deleteNotification.mockImplementation(async id => {
    inbox.splice(inbox.findIndex(item => item.notificationId === id), 1);
  });
  confirmAction.mockResolvedValue(true);
  mountNotificationPage(root, "/login", { loginType: "USER", role: "Customer" });

  const list = root.querySelector("[data-list]");
  await vi.waitFor(() => expect(list.children).toHaveLength(10));
  expect(notificationService.getNotificationDetail).not.toHaveBeenCalled();
  expect(root.querySelector(".notification-tabs").hidden).toBe(true);

  root.querySelector("[data-page-next]").click();
  await vi.waitFor(() => expect(list.textContent).toContain(other.title));
  expect(list.children).toHaveLength(2);
  root.querySelector("[data-page-previous]").click();
  await vi.waitFor(() => expect(list.textContent).toContain(received.title));
  list.querySelector(".notification-item").click();
  await vi.waitFor(() => expect(document.querySelector(".notification-detail").textContent)
    .toContain(received.content));
  expect(notificationService.getNotificationDetail).toHaveBeenCalledWith(received.notificationId);
  document.querySelector(".notification-detail").close();

  list.querySelector("[aria-label='Delete notification']").click();
  await vi.waitFor(() => expect(showToast).toHaveBeenCalled());
  expect(notificationService.deleteNotification).toHaveBeenCalledWith(received.notificationId);
  expect(notificationService.deleteCreatedNotification).not.toHaveBeenCalled();
  expect(list.textContent).not.toContain(received.title);
  expect(inbox).toContain(other);
});

test("Dispatcher uses separate inbox and created search and can hide a created item", async () => {
  const root = loadPage("notification/notification");
  notificationService.searchReceivedNotifications.mockResolvedValue(paged([received]));
  notificationService.searchCreatedNotifications
    .mockResolvedValueOnce(paged([created]))
    .mockResolvedValue(paged([]));
  notificationService.getCreatedNotification.mockResolvedValue(created);
  notificationService.deleteCreatedNotification.mockResolvedValue({});
  confirmAction.mockResolvedValue(true);
  mountNotificationPage(root, "/login", { loginType: "STAFF", role: "Dispatcher" });

  await vi.waitFor(() => expect(root.querySelector(".notification-item--received")).not.toBeNull());
  expect(root.querySelector("[data-create]").textContent).toContain("Emergency");
  root.querySelector("[data-tab='created']").click();
  const item = await vi.waitFor(() => {
    const button = root.querySelector(".notification-item--created");
    expect(button).not.toBeNull();
    return button;
  });
  expect(notificationService.searchCreatedNotifications).toHaveBeenCalledWith(
    expect.objectContaining({ page: 1, pageSize: 10 }),
  );
  item.click();
  await vi.waitFor(() => expect(document.querySelector(".notification-detail").textContent)
    .toContain(created.content));
  expect(notificationService.getCreatedNotification).toHaveBeenCalledWith(created.notificationId);
  document.querySelector(".notification-detail").close();
  root.querySelector("[aria-label='Delete notification']").click();
  await vi.waitFor(() => expect(root.querySelector(".notification-item--created")).toBeNull());
  expect(notificationService.deleteCreatedNotification).toHaveBeenCalledWith(created.notificationId);
  expect(notificationService.deleteNotification).not.toHaveBeenCalled();
});

test("expired login exposes sign-in instead of retrying an unauthorized inbox", async () => {
  const root = loadPage("notification/notification");
  notificationService.listNotifications.mockRejectedValue({ status: 401 });
  mountNotificationPage(root, "/login-needed", { loginType: "USER", role: "Customer" });
  await vi.waitFor(() => expect(root.querySelector("[data-sign-in]").hidden).toBe(false));
  expect(root.querySelector("[data-sign-in]").getAttribute("href")).toBe("/login-needed");
  expect(root.querySelector("[data-retry]").hidden).toBe(true);
  expect(root.querySelector("[data-error-message]").textContent).toContain("session has expired");
});

test("Rescue Mode keeps the community queue paused until the Supporter goes Ready", async () => {
  const root = loadPage("rescue/rescue-management");
  const profile = { isAvailableForSupport: false };
  const availability = {
    getProfile: vi.fn().mockResolvedValue(profile),
    initialize: vi.fn(),
    enable: vi.fn().mockResolvedValue({ isAvailableForSupport: true }),
    dispose: vi.fn(),
  };
  const rescues = { listRescues: vi.fn().mockResolvedValue([]) };
  const assignments = { listPending: vi.fn().mockResolvedValue([]) };
  credibilityService.getAccess.mockResolvedValue({
    score: 90,
    features: [
      { featureCode: "SUPPORTER_READY", isAllowed: true },
      { featureCode: "RESCUE_ACCEPT", isAllowed: true },
    ],
  });
  const dispose = await mountRescueManagementPage(root, { availability, rescues, assignments });
  try {
    expect(root.querySelector("[data-rescue-requests-summary]").textContent).toContain("Mode is off");
    expect(rescues.listRescues).not.toHaveBeenCalled();
    const toggle = root.querySelector("[data-rescue-mode-toggle]");
    toggle.checked = true;
    toggle.dispatchEvent(new Event("change"));
    await vi.waitFor(() => expect(root.querySelector("[data-rescue-mode-title]").textContent)
      .toBe("Ready to help"));
    expect(availability.initialize).toHaveBeenCalledWith(profile, expect.any(Function));
    expect(rescues.listRescues).toHaveBeenCalledOnce();
    expect(assignments.listPending).toHaveBeenCalled();
  } finally {
    dispose();
  }
  expect(availability.dispose).toHaveBeenCalledOnce();
});
