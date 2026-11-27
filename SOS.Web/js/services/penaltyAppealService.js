import { penaltyAppealApi } from '../api/penaltyAppealApi.js';

function data(response) {
  if (!response?.success || !response.data) throw new Error(response?.message || 'Penalty appeal data is unavailable.');
  return response.data;
}

export const penaltyAppealService = {
  mineDetail: async id => data(await penaltyAppealApi.mineDetail(id)),
  submitMine: async (id, reason) => data(await penaltyAppealApi.submitMine(id, reason)),
  list: async filters => data(await penaltyAppealApi.list(
    Object.fromEntries(Object.entries(filters).filter(([, value]) => value !== '')))),
  detail: async id => data(await penaltyAppealApi.detail(id)),
  review: async (id, decision) => data(await penaltyAppealApi.review(id, decision)),
};
