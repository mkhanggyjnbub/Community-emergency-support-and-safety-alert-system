const popupRecipientRoles = new Set(["Customer", "Supporter"]);

export function shouldShowManagedNotificationPopup(notification, role, alreadyShown = false) {
  return Boolean(
    notification?.notificationId &&
    notification.notificationType === "emergency" &&
    popupRecipientRoles.has(role) &&
    !alreadyShown
  );
}

export function createManagedNotificationDialog(notification, documentRef = document) {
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
  close.addEventListener("click", () => dialog.close());

  dialog.append(badge, title, sender, content, time, close);
  dialog.addEventListener("close", () => dialog.remove(), { once: true });
  return dialog;
}
