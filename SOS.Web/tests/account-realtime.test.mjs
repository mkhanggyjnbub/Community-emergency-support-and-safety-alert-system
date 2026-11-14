// @vitest-environment jsdom
import { test, expect, vi, afterEach } from 'vitest';
import { subscribeAccountUpdates } from '../js/realtime/accountUpdates.js';

afterEach(() => vi.useRealTimers());

test('bursts refresh the current tab once and other account types are ignored', async () => {
  vi.useFakeTimers();
  const refresh = vi.fn().mockResolvedValue();
  const stop = subscribeAccountUpdates(refresh, () => 'user');
  document.dispatchEvent(new CustomEvent('sos:account-changed', { detail: { accountType: 'staff' } }));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).not.toHaveBeenCalled();
  for (let i = 0; i < 10; i++) document.dispatchEvent(new CustomEvent('sos:account-changed', { detail: { accountType: 'user' } }));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(1);
  document.dispatchEvent(new Event('sos:account-sync'));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(2);
  stop();
});

test('events during a refresh are queued and logout cancels later updates', async () => {
  vi.useFakeTimers();
  let resolve;
  const refresh = vi.fn().mockImplementationOnce(() => new Promise(r => { resolve = r; })).mockResolvedValue();
  const stop = subscribeAccountUpdates(refresh, () => 'user');
  document.dispatchEvent(new Event('sos:account-sync'));
  await vi.advanceTimersByTimeAsync(300);
  document.dispatchEvent(new Event('sos:account-sync'));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(1);
  resolve(); await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(2);
  document.dispatchEvent(new Event('sos:account-sync'));
  document.dispatchEvent(new Event('sos:logout'));
  await vi.advanceTimersByTimeAsync(300);
  expect(refresh).toHaveBeenCalledTimes(2);
  stop();
});
