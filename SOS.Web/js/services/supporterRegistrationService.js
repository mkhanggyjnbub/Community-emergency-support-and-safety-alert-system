import { supporterRegistrationApi } from '../api/supporterRegistrationApi.js';
const data = response => { if (!response?.success || !response.data) throw new Error(response?.message || 'Could not load your Supporter application.'); return response.data; };
export const supporterRegistrationService = {
  list: async params => data(await supporterRegistrationApi.list(params)),
  detail: async id => data(await supporterRegistrationApi.detail(id)),
  approve: async (id, reason) => { if (!reason.trim() || reason.trim().length > 1000) throw new Error('Provide an approval reason of up to 1000 characters.'); return data(await supporterRegistrationApi.approve(id, reason.trim())); },
  reject: async (id, reason) => { if (!reason.trim() || reason.trim().length > 1000) throw new Error('Provide a rejection reason of up to 1000 characters.'); return data(await supporterRegistrationApi.reject(id, reason.trim())); },
  state: async () => data(await supporterRegistrationApi.state()),
  create: async reason => { if (reason.trim().length > 1000) throw new Error('Your reason must be no longer than 1000 characters.'); return data(await supporterRegistrationApi.create(reason)); },
};
