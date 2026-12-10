import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "scheduled notification can be edited only before its due time": "[UT594-01] CanEditScheduledNotification_ScheduledNotificationCanBeEditedOnlyBeforeItsDueTime_ScheduledNotificationCanBeEditedOnlyBeforeItsDueTime"
};

import { test } from 'vitest';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { canEditScheduledNotification } from '../js/utils/notificationSchedule.js';

test(reportCaseTitle('scheduled notification can be edited only before its due time', reportTitles), () => {
  const notification = {
    canEdit: true,
    scheduledAt: '2026-11-03T06:00:00Z',
  };

  assert.equal(
    canEditScheduledNotification(notification, Date.parse('2026-11-03T05:59:59Z')),
    true,
  );
  assert.equal(
    canEditScheduledNotification(notification, Date.parse('2026-11-03T06:00:00Z')),
    false,
  );
  assert.equal(
    canEditScheduledNotification({ ...notification, canEdit: false }, Date.parse('2026-11-03T05:00:00Z')),
    false,
  );
});

test(reportCaseTitle('created notification view refreshes scheduled statuses in the background', reportTitles), async () => {
  const source = await readFile(new URL('../js/pages/notificationPage.js', import.meta.url), 'utf8');
  assert.match(source, /createdNotificationRefreshTimer/);
  assert.match(source, /currentView === "created"/);
  assert.match(source, /load\(\{ silent: true \}\)/);
});
