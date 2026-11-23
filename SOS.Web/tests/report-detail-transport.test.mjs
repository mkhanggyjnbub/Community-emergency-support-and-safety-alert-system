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
