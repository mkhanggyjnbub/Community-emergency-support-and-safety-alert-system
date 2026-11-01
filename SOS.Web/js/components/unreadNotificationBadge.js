import { notificationService } from "../services/notificationService.js";

/** Keep the shared navigation badge synchronized with confirmed notification data. */
export function mountUnreadNotificationBadge(root = document) {
  const badge = root.querySelector("[data-unread-badge]");
  if (!badge) return () => {};

  const bell = badge.closest("[data-notification-link]");
  const controller = new AbortController();
  const { signal } = controller;
  let loadSequence = 0;

  async function refresh() {
    const sequence = ++loadSequence;
    try {
      const notifications = await notificationService.listNotifications();
      if (signal.aborted || sequence !== loadSequence || !Array.isArray(notifications)) return;
      const unread = notifications.filter((item) => !item.isRead).length;
      badge.textContent = unread > 99 ? "99+" : String(unread);
      badge.hidden = unread === 0;
      bell?.setAttribute("aria-label", unread === 0
        ? "Notifications" : `Notifications, ${unread} unread`);
    } catch {
      // Keep the last confirmed count until REST can synchronize again.
    }
  }

  document.addEventListener("sos:notification-received", refresh, { signal });
  document.addEventListener("sos:notification-read", refresh, { signal });
  document.addEventListener("sos:notification-sync", refresh, { signal });
  void refresh();

  return () => controller.abort();
}
