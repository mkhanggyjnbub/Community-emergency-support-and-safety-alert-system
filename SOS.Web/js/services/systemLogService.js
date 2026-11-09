import { systemLogApi } from '../api/systemLogApi.js';
import { authService } from './authService.js';
import { vietnamToday, addDays, validateStatisticsRange } from './statisticsService.js';
export { vietnamToday, addDays };
export const systemLogService = {
  async requireAccess() {
    const session = await authService.getSession();
    if (session?.loginType !== 'STAFF' || session.role !== 'Administrator') throw new Error('You do not have permission to view system activity.');
  },
  async list(filters) {
    validateStatisticsRange(filters.from,filters.to);
    const response = await systemLogApi.list({...filters, from:`${filters.from}T00:00:00+07:00`,to:`${addDays(filters.to,1)}T00:00:00+07:00`});
    if (response?.success !== true || !response.data) throw new Error(response?.message || 'Could not load system activity. Please retry.');
    return response.data;
  },
};
