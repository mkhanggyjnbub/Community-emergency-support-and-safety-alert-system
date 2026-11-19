import { statisticsApi } from '../api/statisticsApi.js';
import { authService } from './authService.js';
export const STATISTICS_KINDS = ['sos', 'users', 'rescue', 'false-sos'];
export const MAP_STATISTICS_KINDS = Object.freeze(['checkpoints', 'dangerous-routes', 'danger-zones']);
export const DISPATCHER_STATISTICS_KINDS = Object.freeze(['sos', 'rescue', 'false-sos']);
function data(response) {
  if (response?.success !== true || !response.data) throw new Error(response?.message || 'Statistics are unavailable.');
  return response.data;
}
export function vietnamToday(now = Date.now()) { return new Date(now + 7 * 3600000).toISOString().slice(0, 10); }
export function addDays(date, days) { const result = new Date(`${date}T00:00:00Z`); result.setUTCDate(result.getUTCDate() + days); return result.toISOString().slice(0, 10); }
export function validateStatisticsRange(from, to) {
  const valid = value => /^\d{4}-\d{2}-\d{2}$/.test(value || '') && Number.isFinite(Date.parse(`${value}T00:00:00Z`)) && new Date(`${value}T00:00:00Z`).toISOString().slice(0, 10) === value;
  if (!valid(from) || !valid(to) || from < '2000-01-01' || from > to || to > vietnamToday() || (Date.parse(to) - Date.parse(from)) / 86400000 > 365)
    throw new Error('Select a valid date range of up to 366 days, ending no later than today.');
}
export const statisticsService = {
  async mapOverview(filters, options) {
    validateStatisticsRange(filters.from, filters.to);
    const result = data(await statisticsApi.mapOverview(filters, options));
    if (!Array.isArray(result.sections) || result.sections.length !== MAP_STATISTICS_KINDS.length ||
        MAP_STATISTICS_KINDS.some(kind => result.sections.filter(section => section.kind === kind).length !== 1)) {
      throw new Error('Unexpected map statistics response.');
    }
    return result;
  },
  async mapDetail(kind, filters, options) {
    if (!MAP_STATISTICS_KINDS.includes(kind)) throw new Error('Map statistics type not found.');
    validateStatisticsRange(filters.from, filters.to);
    return data(await statisticsApi.mapDetail(kind, filters, options));
  },
  async dispatcherOverview(filters, options) {
    validateStatisticsRange(filters.from, filters.to);
    const result = data(await statisticsApi.dispatcherOverview(filters, options));
    if (!Array.isArray(result.sections) || result.sections.length !== 3 ||
        DISPATCHER_STATISTICS_KINDS.some(kind => result.sections.filter(section => section.kind === kind).length !== 1)) {
      throw new Error('Unexpected dispatcher statistics response.');
    }
    return result;
  },
  async requireAccess() {
    const session = await authService.getSession();
    if (session?.loginType !== 'STAFF' || session.role !== 'Administrator') {
      const error = new Error('You do not have permission to access statistics.'); error.status = session ? 403 : 401; throw error;
    }
    return session;
  },
  async overview(filters, options) { validateStatisticsRange(filters.from, filters.to); return data(await statisticsApi.overview(filters, options)); },
  async detail(kind, filters, options) {
    if (MAP_STATISTICS_KINDS.includes(kind)) return this.mapDetail(kind, filters, options);
    if (!STATISTICS_KINDS.includes(kind)) throw new Error('Statistics type not found.');
    validateStatisticsRange(filters.from, filters.to); return data(await statisticsApi.detail(kind, filters, options));
  },
};
