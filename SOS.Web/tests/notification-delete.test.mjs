import { test } from 'vitest';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

test('notification page exposes delete actions for received and created views', async () => {
  const [api, page] = await Promise.all([
    readFile(new URL('../js/api/notificationApi.js', import.meta.url), 'utf8'),
    readFile(new URL('../js/pages/notificationPage.js', import.meta.url), 'utf8'),
  ]);
  assert.match(api, /deleteCreated/);
  assert.match(api, /apiClient\.delete\(`\/notifications\/\$\{encodeURIComponent\(notificationId\)\}`\)/);
  assert.match(page, /notification-item__delete/);
  assert.match(page, /deleteCreatedNotification/);
  assert.match(page, /deleteNotification/);
});

test('notification detail opens from list data before awaiting the detail request', async () => {
  const source = await readFile(new URL('../js/pages/notificationPage.js', import.meta.url), 'utf8');
  assert.match(source, /createModal\(\{ title: notification\.title, content: notification\.summary \}\)/);
  assert.match(source, /await notificationService\.getNotificationDetail\(notificationId\)/);
});
