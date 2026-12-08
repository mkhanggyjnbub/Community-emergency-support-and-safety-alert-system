import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "Supporter presence sends immediately and every 30 seconds": "[UT527-02] SupporterPresenceHeartbeat_SupporterPresenceSendsImmediatelyAndEvery30Seconds_SupporterPresenceSendsImmediatelyAndEvery30Seconds",
  "Supporter presence does not overlap heartbeat requests": "[UT527-01] SupporterPresenceHeartbeat_SupporterPresenceDoesNotOverlapHeartbeatRequests_SupporterPresenceDoesNotOverlapHeartbeatRequests"
};

import { test } from "vitest";
import assert from "node:assert/strict";
import {
  createSupporterPresenceHeartbeat,
  SUPPORTER_PRESENCE_HEARTBEAT_MS,
} from "../js/realtime/supporterPresenceHeartbeat.js";

test(reportCaseTitle("Supporter presence sends immediately and every 30 seconds", reportTitles), async () => {
  let sends = 0;
  let scheduledCallback = null;
  let scheduledDelay = null;
  let clearedId = null;
  const heartbeat = createSupporterPresenceHeartbeat({
    send: async () => { sends += 1; },
    setIntervalFn: (callback, delay) => {
      scheduledCallback = callback;
      scheduledDelay = delay;
      return 17;
    },
    clearIntervalFn: (id) => { clearedId = id; },
  });

  await heartbeat.start();
  assert.equal(sends, 1);
  assert.equal(scheduledDelay, SUPPORTER_PRESENCE_HEARTBEAT_MS);

  scheduledCallback();
  await Promise.resolve();
  await Promise.resolve();
  assert.equal(sends, 2);

  heartbeat.stop();
  assert.equal(clearedId, 17);
});

test(reportCaseTitle("Supporter presence does not overlap heartbeat requests", reportTitles), async () => {
  let resolveFirst;
  let sends = 0;
  let scheduledCallback = null;
  const heartbeat = createSupporterPresenceHeartbeat({
    send: () => {
      sends += 1;
      return new Promise((resolve) => { resolveFirst = resolve; });
    },
    setIntervalFn: (callback) => {
      scheduledCallback = callback;
      return 21;
    },
    clearIntervalFn: () => {},
  });

  const firstPulse = heartbeat.start();
  await Promise.resolve();
  scheduledCallback();
  assert.equal(sends, 1);

  resolveFirst();
  await firstPulse;
  heartbeat.stop();
});
