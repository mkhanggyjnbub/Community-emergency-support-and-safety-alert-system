// @vitest-environment jsdom
import { test, expect, vi, afterEach } from 'vitest';
import { readFileSync } from 'node:fs';
import { mountSosMonitoringPage, isOverdueWaitingSos } from '../js/pages/sosMonitoringPage.js';

afterEach(() => { window.dispatchEvent(new Event('pagehide')); vi.useRealTimers(); document.body.replaceChildren(); });

test('only unassigned pending SOS older than 60 seconds needs coordination', () => {
  const now = Date.parse('2026-11-16T00:02:00Z');
  const item = { status: 'pending', triggeredAt: '2026-11-16T00:01:00Z', acceptedSupporterCount: 0 };
  expect(isOverdueWaitingSos(item, now)).toBe(false);
  expect(isOverdueWaitingSos(item, now + 1)).toBe(true);
  expect(isOverdueWaitingSos({ ...item, status: 'active' }, now + 1)).toBe(false);
  expect(isOverdueWaitingSos({ ...item, acceptedSupporterCount: 1 }, now + 1)).toBe(false);
  expect(isOverdueWaitingSos({ ...item, triggeredAt: 'invalid' }, now + 1)).toBe(false);
});

test('clock highlights waiting SOS and SignalR rescue event clears alert after acceptance', async () => {
  vi.useFakeTimers(); vi.setSystemTime(new Date('2026-11-16T00:00:59Z'));
  document.body.innerHTML = readFileSync('pages/sos/sos-monitoring.html', 'utf8');
  const item = { sosRequestId: 'sos-1', requesterName: 'Test', status: 'pending', triggeredAt: '2026-11-16T00:00:00Z', acceptedSupporterCount: 0 };
  const services = { listMonitoringRequests: vi.fn(async () => [{ ...item }]), getTracking: vi.fn(async () => ({ ...item, supporters: [] })) };
  const page = mountSosMonitoringPage(document.querySelector('[data-feature="sos-monitoring"]'), services);
  await vi.advanceTimersByTimeAsync(0);
  expect(document.querySelector('[data-sos-filter="waiting"]').dataset.overdue).toBe('false');
  await vi.advanceTimersByTimeAsync(2000);
  expect(document.querySelector('.sos-request-row').dataset.overdue).toBe('true');
  expect(document.querySelector('[data-sos-filter="waiting"]').dataset.overdue).toBe('true');
  item.status = 'active'; item.acceptedSupporterCount = 1;
  document.dispatchEvent(new CustomEvent('sos:rescue-status-changed'));
  await vi.advanceTimersByTimeAsync(0);
  expect(services.listMonitoringRequests).toHaveBeenCalledTimes(2);
  expect(document.querySelector('[data-sos-filter="waiting"]').dataset.overdue).toBe('false');
  expect(document.querySelector('.sos-request-row')).toBeNull();
  page.dispose();
});

test('report deep link selects the resolved SOS from the hash', async () => {
  window.history.replaceState({}, '', '#id=reported-sos');
  document.body.innerHTML = readFileSync('pages/sos/sos-monitoring.html', 'utf8');
  const item = { sosRequestId: 'reported-sos', requesterName: 'Reported requester', status: 'resolved' };
  const services = {
    listMonitoringRequests: vi.fn(async () => [{ sosRequestId: 'other-sos', status: 'pending' }, item]),
    getTracking: vi.fn(async () => ({ ...item, supporters: [] })),
  };
  mountSosMonitoringPage(document.querySelector('[data-feature="sos-monitoring"]'), services);
  try {
    await vi.waitFor(() => expect(services.getTracking).toHaveBeenCalledWith('reported-sos'));
    expect(document.querySelector('[data-sos-filter="resolved"]').getAttribute('aria-pressed')).toBe('true');
  } finally {
    window.history.replaceState({}, '', window.location.pathname);
  }
});
