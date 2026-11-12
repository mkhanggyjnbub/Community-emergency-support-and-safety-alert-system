import { supporterCoordinationApi as api } from '../api/supporterCoordinationApi.js';
const data = r => { if (!r?.success || r.data == null) throw new Error(r?.message || 'Could not complete this coordination request.'); return r.data; };
export const supporterCoordinationService = Object.fromEntries(Object.entries(api).map(([name, call]) => [name, async (...args) => data(await call(...args))]));
