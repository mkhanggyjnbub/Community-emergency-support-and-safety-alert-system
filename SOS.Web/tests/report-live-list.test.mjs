// @vitest-environment jsdom
import { test, expect, vi } from 'vitest';
import { readFileSync } from 'node:fs';
vi.mock('../js/services/reportService.js', () => ({ reportService: { requireAccess: vi.fn().mockResolvedValue(), getSubjects: vi.fn(), getSubjectReports: vi.fn() } }));
import { reportService } from '../js/services/reportService.js';
import { mountReportManagement } from '../js/pages/report-management.js';
test('live refresh retains approved tab, page and applied filters', async () => {
  document.body.innerHTML = readFileSync('SOS.Web/pages/report/report-management.html', 'utf8');
  const item = { subjectId: '1', accountType: 'user', fullName: 'Before', role: 'Customer', reportCount: 12 };
  reportService.getSubjects.mockResolvedValue({ items: [item], totalCount: 40 });
  await mountReportManagement();
  document.getElementById('reportSearch').value = 'saved filter';
  document.getElementById('reportFilters').dispatchEvent(new Event('submit', { cancelable: true }));
  await vi.waitFor(() => expect(reportService.getSubjects).toHaveBeenCalledTimes(2));
  document.getElementById('validReportsTab').click();
  await vi.waitFor(() => expect(reportService.getSubjects).toHaveBeenCalledTimes(3));
  document.getElementById('subjectsNext').click();
  await vi.waitFor(() => expect(reportService.getSubjects).toHaveBeenCalledTimes(4));
  document.getElementById('reportSearch').value = 'unsubmitted';
  reportService.getSubjects.mockResolvedValue({ items: [{ ...item, fullName: 'After', reportCount: 15 }], totalCount: 40 });
  document.dispatchEvent(new Event('sos:report-changed'));
  await vi.waitFor(() => expect(document.getElementById('reportSubjectsBody').textContent).toContain('After'));
  expect(reportService.getSubjects.mock.lastCall[0]).toMatchObject({ search: 'saved filter', page: 2, view: 'valid' });
  document.dispatchEvent(new Event('sos:logout'));
  window.dispatchEvent(new Event('pagehide'));
  document.body.replaceChildren();
});

