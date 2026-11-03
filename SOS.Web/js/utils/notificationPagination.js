export const NOTIFICATION_PAGE_SIZE = 5;

export function paginateNotifications(notifications, visibleCount = NOTIFICATION_PAGE_SIZE) {
  const unique = [];
  const seen = new Set();
  for (const notification of Array.isArray(notifications) ? notifications : []) {
    if (!notification?.notificationId || seen.has(notification.notificationId)) continue;
    seen.add(notification.notificationId);
    unique.push(notification);
  }

  const count = Math.max(NOTIFICATION_PAGE_SIZE, Number(visibleCount) || NOTIFICATION_PAGE_SIZE);
  const items = unique.slice(0, count);
  return {
    items,
    total: unique.length,
    remaining: Math.max(unique.length - items.length, 0),
    hasMore: items.length < unique.length,
  };
}

export function nextNotificationVisibleCount(currentCount) {
  return Math.max(NOTIFICATION_PAGE_SIZE, Number(currentCount) || 0) + NOTIFICATION_PAGE_SIZE;
}
