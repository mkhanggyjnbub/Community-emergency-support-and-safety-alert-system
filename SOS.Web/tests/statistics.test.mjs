import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "Vietnam dates roll over at 17 UTC and invalid dates are rejected": "[UT578-01] StatisticsRangeAccessAndFormatting_VietnamDatesRollOverAt17UTCAndInvalidDatesAreRejected_VietnamDatesRollOverAt17UTCAndInvalidDatesAreRejected",
  "only administrator staff sessions can load statistics": "[UT578-04] StatisticsRangeAccessAndFormatting_OnlyAdministratorStaffSessionsCanLoadStatistics_OnlyAdministratorStaffSessionsCanLoadStatistics",
  "cards preserve the date range and do not invent growth with no baseline": "[UT578-02] StatisticsRangeAccessAndFormatting_TheDateRangeAndDoNotInventGrowthWithNoBaseline_PreserveTheDateRangeAndDoNotInventGrowthWithNoBaseline",
  "detail safely renders database names and paginates records": "[UT578-03] StatisticsRangeAccessAndFormatting_DetailSafelyRendersDatabaseNamesAndPaginatesRecords_DetailSafelyRendersDatabaseNamesAndPaginatesRecords"
};

// @vitest-environment jsdom
import { beforeEach, afterEach, test, expect, vi } from 'vitest';
vi.mock('../js/services/authService.js', () => ({ authService: { getSession: vi.fn() }, loginPage: () => '/login' }));
vi.mock('../js/api/statisticsApi.js', () => ({ statisticsApi: { overview: vi.fn(), detail: vi.fn() } }));
import { statisticsService, vietnamToday, validateStatisticsRange } from '../js/services/statisticsService.js';
import { authService } from '../js/services/authService.js';
import { renderStatisticsOverview, renderStatisticsDetail, formatStatistic } from '../js/pages/statistics.js';
beforeEach(() => vi.clearAllMocks()); afterEach(() => document.body.replaceChildren());
const section = { kind: 'users', title: 'User Statistics', description: 'Growth', total: 0, previousTotal: 0, changePercent: null,
  metrics: [{ key: 'accounts', label: 'Total accounts', value: 4 }, { key: 'supporters', label: 'Supporters', value: 2 }, { key: 'verified', label: 'eKYC approved', value: 0 }],
  trend: [{ date: '2026-11-01', count: 0 }], distributions: { 'Current roles': [{ label: '<img src=x>', count: 4 }] },
  rows: [{ name: '<script>bad()</script>', category: 'Customer', status: 'active', at: '2026-11-01T17:00:00Z', points: 100 }], rowCount: 21, page: 1, pageSize: 20, definition: 'Current snapshot' };
test(reportCaseTitle('Vietnam dates roll over at 17 UTC and invalid dates are rejected', reportTitles), () => {
  expect(vietnamToday(Date.parse('2026-11-01T17:00:00Z'))).toBe('2026-11-02');
  expect(() => validateStatisticsRange('2026-02-30', '2026-03-01')).toThrow();
  expect(() => validateStatisticsRange('2026-11-01', '2026-01-01')).toThrow();
});
test(reportCaseTitle('only administrator staff sessions can load statistics', reportTitles), async () => {
  for (const session of [null, { role: 'Dispatcher', loginType: 'STAFF' }, { role: 'Administrator', loginType: 'USER' }]) {
    authService.getSession.mockResolvedValue(session); await expect(statisticsService.requireAccess()).rejects.toThrow();
  }
  authService.getSession.mockResolvedValue({ role: 'Administrator', loginType: 'STAFF' }); await expect(statisticsService.requireAccess()).resolves.toBeTruthy();
  authService.getSession.mockResolvedValue({ role: 'MapModerator', loginType: 'STAFF' }); await expect(statisticsService.requireAccess()).resolves.toBeTruthy();
});
test(reportCaseTitle('cards preserve the date range and do not invent growth with no baseline', reportTitles), () => {
  const box = document.createElement('div'); renderStatisticsOverview(box, { range: { from: '2026-11-01', to: '2026-11-04' }, sections: [section] });
  expect(box.querySelector('a').getAttribute('href')).toContain('kind=users&from=2026-11-01&to=2026-11-04');
  expect(box.textContent).not.toMatch(/NaN|Infinity/); expect(box.querySelector('svg[role="img"]')).toBeTruthy();
  expect(formatStatistic(null, 'percent')).toBe('—'); expect(formatStatistic(125, 'seconds')).toBe('2m 5s');
});
test(reportCaseTitle('detail safely renders database names and paginates records', reportTitles), () => {
  const box = document.createElement('div'), change = vi.fn(); renderStatisticsDetail(box, { section }, change);
  expect(box.querySelector('script')).toBeNull(); expect(box.querySelector('img')).toBeNull();
  expect(box.textContent).toContain('<script>bad()</script>');
  expect(box.querySelector('nav button').disabled).toBe(true);
  [...box.querySelectorAll('nav button')].at(-1).click(); expect(change).toHaveBeenCalledWith(2);
});
