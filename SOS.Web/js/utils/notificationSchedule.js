export function canEditScheduledNotification(notification, now = Date.now()) {
  if (notification?.canEdit !== true || !notification.scheduledAt) return false;
  const scheduledAt = Date.parse(notification.scheduledAt);
  return Number.isFinite(scheduledAt) && scheduledAt > now;
}
