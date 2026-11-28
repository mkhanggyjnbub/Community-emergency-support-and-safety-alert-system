const popupRecipientRoles = new Set(["Customer", "Supporter", "Dispatcher"]);
const popupNotificationTypes = new Set(["emergency", "sos_alert", "rescue_accepted", "rescue_cancelled", "additional_rescue_support", "additional_rescue_accepted", "sos_cancelled", "sos_safe", "sos_support_continued", "supporter_lifecycle_changed", "credibility_access_changed"]);
const supporterOnlyPopupTypes = new Set(["sos_alert", "additional_rescue_support"]);
const invitationPopupMaxAgeMs = 15 * 60 * 1000;

function isCurrentInvitation(notification, now = Date.now()) {
  if (!["sos_alert", "additional_rescue_support"].includes(notification?.notificationType)) return true;
  const createdAt = Date.parse(notification.createdAt);
  if (!Number.isFinite(createdAt)) return false;
  const age = now - createdAt;
  return age >= -60_000 && age <= invitationPopupMaxAgeMs;
}

export function shouldShowManagedNotificationPopup(notification, role, alreadyShown = false) {
  const roleCanReceive = role === "Dispatcher"
    ? ["sos_support_continued", "credibility_access_changed"].includes(notification?.notificationType)
    : popupRecipientRoles.has(role);
  return Boolean(
    notification?.notificationId &&
    popupNotificationTypes.has(notification.notificationType) &&
    (!supporterOnlyPopupTypes.has(notification.notificationType) || role === "Supporter") &&
    isCurrentInvitation(notification) &&
    notification.isRead !== true &&
    roleCanReceive &&
    !alreadyShown
  );
}

export function createManagedNotificationDialog(
  notification,
  documentRef = document,
  onAcknowledge = null,
) {
  const emergency = notification.notificationType === "emergency";
  const dialog = documentRef.createElement("dialog");
  dialog.className = `managed-notification-popup managed-notification-popup--${emergency ? "emergency" : "normal"}`;

  const badge = documentRef.createElement("div");
  badge.className = "managed-notification-popup__badge";
  badge.textContent = emergency ? "EMERGENCY ALERT" : "NOTIFICATION";

  const title = documentRef.createElement("h2");
  title.textContent = notification.title || (emergency ? "Emergency alert" : "New notification");

  const sender = documentRef.createElement("p");
  sender.className = "managed-notification-popup__sender";
  sender.textContent = `From: ${notification.senderName || "Community SOS"} (${notification.senderRole || "System"})`;

  const content = documentRef.createElement("p");
  content.className = "managed-notification-popup__content";
  content.textContent = notification.summary || "";

  const time = documentRef.createElement("p");
  time.className = "managed-notification-popup__time";
  time.textContent = `Notification time: ${new Intl.DateTimeFormat("en-GB", {
    timeZone: "Asia/Ho_Chi_Minh", dateStyle: "medium", timeStyle: "short",
  }).format(new Date(notification.createdAt))} (UTC+7)`;

  const close = documentRef.createElement("button");
  close.type = "button";
  close.textContent = emergency ? "Acknowledge" : "Close";
  const error = documentRef.createElement("p");
  error.className = "managed-notification-popup__error";
  error.setAttribute("role", "alert");
  error.hidden = true;
  close.addEventListener("click", async () => {
    if (close.disabled) return;
    close.disabled = true;
    error.hidden = true;
    try {
      await onAcknowledge?.();
      dialog.close();
    } catch {
      error.textContent = "Could not acknowledge this notification. Please try again.";
      error.hidden = false;
      close.disabled = false;
    }
  });

  dialog.append(badge, title, sender, content, time, error, close);
  dialog.addEventListener("close", () => dialog.remove(), { once: true });
  return dialog;
}
