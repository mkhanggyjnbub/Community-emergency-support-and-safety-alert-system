import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "registration, account and reconnect invalidations coalesce and unsubscribe": "[UT528-02] SubscribeSupporterUpdates_RegistrationAccountAndReconnectInvalidationsCoalesceAndUnsubscribe_RegistrationAccountAndReconnectInvalidationsCoalesceAndUnsubscribe",
  "events arriving during a fetch cause one trailing refresh": "[UT528-01] SubscribeSupporterUpdates_EventsArrivingDuringAFetchCauseOneTrailingRefresh_EventsArrivingDuringAFetchCauseOneTrailingRefresh"
};

// @vitest-environment jsdom
import { test, expect, vi, afterEach } from 'vitest';
import { subscribeSupporterUpdates } from '../js/realtime/supporterUpdates.js';
afterEach(() => { document.dispatchEvent(new Event('sos:logout')); vi.useRealTimers(); });

test(reportCaseTitle('registration, account and reconnect invalidations coalesce and unsubscribe', reportTitles), async () => {
  vi.useFakeTimers(); const refresh = vi.fn(async () => {});
  const stop = subscribeSupporterUpdates(refresh);
  document.dispatchEvent(new Event('sos:supporter-registration-changed'));
  document.dispatchEvent(new Event('sos:account-changed'));
  await vi.advanceTimersByTimeAsync(250); expect(refresh).toHaveBeenCalledTimes(1);
  document.dispatchEvent(new Event('sos:supporter-registration-sync'));
  await vi.advanceTimersByTimeAsync(250); expect(refresh).toHaveBeenCalledTimes(2);
  stop(); document.dispatchEvent(new Event('sos:account-sync'));
  await vi.advanceTimersByTimeAsync(500); expect(refresh).toHaveBeenCalledTimes(2);
});

test(reportCaseTitle('events arriving during a fetch cause one trailing refresh', reportTitles), async () => {
  vi.useFakeTimers(); let finish;
  const refresh = vi.fn().mockImplementationOnce(() => new Promise(resolve => { finish = resolve; })).mockResolvedValue(undefined);
  subscribeSupporterUpdates(refresh);
  document.dispatchEvent(new Event('sos:supporter-registration-changed'));
  await vi.advanceTimersByTimeAsync(250);
  document.dispatchEvent(new Event('sos:supporter-registration-changed'));
  document.dispatchEvent(new Event('sos:account-changed'));
  finish(); await vi.advanceTimersByTimeAsync(250);
  expect(refresh).toHaveBeenCalledTimes(2);
});
