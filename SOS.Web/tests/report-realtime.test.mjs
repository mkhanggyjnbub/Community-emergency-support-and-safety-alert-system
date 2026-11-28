// @vitest-environment jsdom
import { test, expect, vi, afterEach } from 'vitest';
import { subscribeReportUpdates } from '../js/realtime/reportUpdates.js';

afterEach(() => vi.useRealTimers());

test('bursts are coalesced and reconnect refreshes again', async () => {
  vi.useFakeTimers();
  const refresh = vi.fn().mockResolvedValue();
  const stop = subscribeReportUpdates(refresh);
  for (let i = 0; i < 10; i++) document.dispatchEvent(new CustomEvent('sos:report-changed', { detail: { accountType: 'user' } }));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(1);
  document.dispatchEvent(new Event('sos:report-sync'));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(2);
  stop();
});

test('events during a refresh are queued and logout cancels later updates', async () => {
  vi.useFakeTimers();
  let resolve;
  const refresh = vi.fn().mockImplementationOnce(() => new Promise(r => { resolve = r; })).mockResolvedValue();
  const stop = subscribeReportUpdates(refresh);
  document.dispatchEvent(new Event('sos:report-sync'));
  await vi.advanceTimersByTimeAsync(300);
  document.dispatchEvent(new Event('sos:report-sync'));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(1);
  resolve(); await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(2);
  document.dispatchEvent(new Event('sos:report-sync'));
  document.dispatchEvent(new Event('sos:logout'));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(2);
  stop();
});
