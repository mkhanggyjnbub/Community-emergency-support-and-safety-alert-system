// @vitest-environment jsdom
import { afterEach, expect, test, vi } from 'vitest';
import { renderSubjectReports, openReportDetail } from '../js/pages/report-management.js';
const id = '019a4000-0000-7000-8000-000000000001';
afterEach(() => { vi.unstubAllGlobals(); document.body.replaceChildren(); window.localStorage.clear(); });
test('View detail calls the report API using the selected report ID through the real service/client', async () => {
  HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  const fetch = vi.fn(async input => {
    const path = new URL(input).pathname;
    const data = path.endsWith('/target')
      ? { type: 'checkpoint', id: 'checkpoint-1', name: 'Checkpoint', isAvailable: true, content: 'Target content' }
      : path.includes('/participants/')
        ? { fullName: 'Participant', role: 'Customer', status: 'Active', isVerified: true }
        : {
            report: { reportId: id, targetType: 'checkpoint', reason: 'Reason', reporterName: 'Reporter', status: 'pending', createdAt: '2026-11-03T00:00:00Z' },
            target: { type: 'checkpoint', name: 'Checkpoint', isAvailable: true }, allowedNextStatuses: ['reviewing'], history: []
          };
    return new Response(JSON.stringify({ success: true, data }), { status: 200, headers: { 'content-type': 'application/json' } });
  });
  vi.stubGlobal('fetch', fetch);
  const body = document.createElement('tbody'); document.body.append(body);
  renderSubjectReports(body, [{ reportId: id, targetType: 'checkpoint', reason: 'Reason', status: 'pending' }], reportId => openReportDetail(reportId));
  body.querySelector('button').click();
  await vi.waitFor(() => expect(document.querySelector('.report-review-form')).not.toBeNull());
  expect(new URL(fetch.mock.calls[0][0]).pathname).toBe(`/api/report/${id}`);
  expect(fetch.mock.calls[0][1].method).toBe('GET');
  expect(document.querySelector('dialog').textContent).toContain('checkpoint');
});

test.each([
  [10.5, 106.5, true],
  [null, 106.5, false],
  [91, 106.5, false],
])('SOS detail shows the map link only with valid coordinates (%s, %s)', async (latitude, longitude, visible) => {
  HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  const target = { type: 'sos', id: 'sos-1', isAvailable: true, latitude, longitude, content: 'SOS content' };
  vi.stubGlobal('fetch', vi.fn(async input => {
    const path = new URL(input).pathname;
    const data = path.endsWith('/target') ? target : path.endsWith(id)
      ? { report: { reportId: id, targetType: 'sos', status: 'valid' }, target, allowedNextStatuses: [], history: [] }
      : { fullName: 'Participant', role: 'Customer', status: 'Active' };
    return Response.json({ success: true, data });
  }));

  const dialog = openReportDetail(id, undefined, { readOnly: true });
  await vi.waitFor(() => expect(dialog.textContent).toContain('SOS content'));
  const link = [...dialog.querySelectorAll('a')].find(item => item.textContent === 'View SOS location on map');
  if (!visible) {
    expect(link).toBeUndefined();
    return;
  }
  const url = new URL(link.href);
  expect(url.pathname).toContain('/pages/map/map.html');
  expect(url.searchParams.get('reportId')).toBe(id);
  expect(url.hash).toBe(`#reportId=${id}`);
});

test.each([
  { type: 'sos', id: 'sos-1', isAvailable: true },
  { type: 'app_user', id: 'supporter-1', parentType: 'sos', parentId: 'sos-1', isAvailable: true },
])('links $type report to the SOS detail', async target => {
  HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  vi.stubGlobal('fetch', vi.fn(async input => {
    const path = new URL(input).pathname;
    const data = path.endsWith('/target') ? target : path.endsWith(id)
      ? { report: { reportId: id, targetType: target.type, status: 'valid' }, target, allowedNextStatuses: [], history: [] }
      : { fullName: 'Participant', role: 'Customer', status: 'Active' };
    return Response.json({ success: true, data });
  }));
  const dialog = openReportDetail(id, undefined, { readOnly: true });
  const detailLink = () => [...dialog.querySelectorAll('a')].find(link => link.textContent === 'View SOS request detail');
  await vi.waitFor(() => expect(detailLink()).toBeDefined());
  const url = new URL(detailLink().href);
  expect(url.pathname).toContain('/pages/sos/sos-monitoring.html');
  expect(url.searchParams.get('id')).toBe('sos-1');
  expect(url.hash).toBe('#id=sos-1');
});
