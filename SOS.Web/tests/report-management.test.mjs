// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
vi.mock('../js/services/reportService.js', () => ({ reportService: { getDetail: vi.fn(), updateStatus: vi.fn(), requireAdmin: vi.fn() } }));
import { reportService } from '../js/services/reportService.js';
import { renderReportSubjects, renderSubjectReports, openReportDetail } from '../js/pages/report-management.js';
beforeEach(() => {
  vi.clearAllMocks(); HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  HTMLDialogElement.prototype.close = function () { this.dispatchEvent(new Event('close')); };
});
afterEach(() => document.body.replaceChildren());
const detail = { report: { reportId: 'r1', status: 'reviewing', reviewedAt: '2026-11-02T00:00:00Z', reason: '<img onerror=bad>', reporterName: 'Reporter', targetType: 'comment' }, target: { isAvailable: true, content: 'Text' }, allowedNextStatuses: ['valid', 'invalid'], history: [] };
test('subject list displays role, active report counts and preserves descending API order', () => {
  const body = document.createElement('tbody');
  renderReportSubjects(body, [{ subjectId: '1', code: 'U1', fullName: 'Tên từ DB', role: 'Supporter', reportCount: 8, pendingCount: 5, reviewingCount: 3 }, { subjectId: '2', code: 'U2', role: 'Customer', reportCount: 2, pendingCount: 1, reviewingCount: 1 }], vi.fn());
  expect([...body.querySelectorAll('.report-count')].map(e => e.textContent)).toEqual(['8', '2']);
  expect(body.textContent).toContain('Supporter'); expect(body.textContent).toContain('Tên từ DB');
});
test('drilldown renders untrusted reason as text', () => {
  const body = document.createElement('tbody'); renderSubjectReports(body, [{ ...detail.report, reason: '<img src=x>' }], vi.fn());
  expect(body.querySelector('img')).toBeNull(); expect(body.textContent).toContain('<img src=x>');
});
test('review submission uses the snapshot and reloads data only after success', async () => {
  reportService.getDetail.mockResolvedValue(detail); reportService.updateStatus.mockResolvedValue({ status: 'valid' });
  const saved = vi.fn(); const dialog = openReportDetail('r1', saved);
  await vi.waitFor(() => expect(dialog.querySelector('form')).not.toBeNull());
  dialog.querySelector('select').value = 'valid'; dialog.querySelector('textarea').value = 'Verified evidence';
  dialog.querySelector('form').dispatchEvent(new Event('submit', { cancelable: true }));
  await vi.waitFor(() => expect(saved).toHaveBeenCalledOnce());
  expect(reportService.updateStatus).toHaveBeenCalledWith(detail.report, 'valid', 'Verified evidence');
  expect(dialog.querySelector('img')).toBeNull();
});
test('a concurrent change blocks resubmission until an explicit reload', async () => {
  reportService.getDetail.mockResolvedValue(detail); reportService.updateStatus.mockRejectedValue(Object.assign(new Error('Conflict'), { status: 409 }));
  const dialog = openReportDetail('r1'); await vi.waitFor(() => expect(dialog.querySelector('form')).not.toBeNull());
  dialog.querySelector('select').value = 'invalid'; dialog.querySelector('textarea').value = 'Reason';
  dialog.querySelector('form').dispatchEvent(new Event('submit', { cancelable: true }));
  await vi.waitFor(() => expect(dialog.textContent).toContain('Reload the report before continuing'));
  expect(dialog.querySelector('[type="submit"]').disabled).toBe(true);
  expect(dialog.querySelector('textarea').value).toBe('Reason');
});
