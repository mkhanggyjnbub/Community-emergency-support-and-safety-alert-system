import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "notification list reveals five items at a time": "[UT593-02] NotificationListPagination_NotificationListRevealsFiveItemsAtATime_NotificationListRevealsFiveItemsAtATime",
  "notification list does not count duplicate IDs twice": "[UT593-01] NotificationListPagination_NotificationListDoesNotCountDuplicateIDsTwice_NotificationListDoesNotCountDuplicateIDsTwice"
};

import { test } from 'vitest';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import {
  nextNotificationVisibleCount,
  paginateNotifications,
} from '../js/utils/notificationPagination.js';

const notifications = Array.from({ length: 12 }, (_, index) => ({
  notificationId: `notification-${index + 1}`,
}));

test(reportCaseTitle('notification list reveals five items at a time', reportTitles), () => {
  const first = paginateNotifications(notifications);
  assert.equal(first.items.length, 5);
  assert.equal(first.remaining, 7);
  assert.equal(first.hasMore, true);

  const second = paginateNotifications(
    notifications,
    nextNotificationVisibleCount(first.items.length),
  );
  assert.equal(second.items.length, 10);
  assert.equal(second.remaining, 2);

  const third = paginateNotifications(
    notifications,
    nextNotificationVisibleCount(second.items.length),
  );
  assert.equal(third.items.length, 12);
  assert.equal(third.hasMore, false);
});

test(reportCaseTitle('notification list does not count duplicate IDs twice', reportTitles), () => {
  const page = paginateNotifications([
    notifications[0],
    notifications[0],
    ...notifications.slice(1, 6),
  ]);
  assert.equal(page.total, 6);
  assert.equal(page.items.length, 5);
  assert.equal(page.remaining, 1);
});

test(reportCaseTitle('staff notification page uses a dedicated scroll panel and pagination controls', reportTitles), async () => {
  const [html, source] = await Promise.all([
    readFile(new URL('../pages/notification/notification.html', import.meta.url), 'utf8'),
    readFile(new URL('../js/pages/notificationPage.js', import.meta.url), 'utf8'),
  ]);
  assert.match(html, /data-list-panel/);
  assert.match(html, /data-pagination/);
  assert.match(html, /data-page-previous/);
  assert.match(html, /data-page-next/);
  assert.match(source, /NOTIFICATION_PAGE_SIZE/);
  assert.match(source, /notification-list-panel--managed/);
});
