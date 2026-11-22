import { apiClient } from "./apiClient.js";

const base = "/admin/credibility-access-rules";

export const credibilityAccessRuleApi = {
  list: () => apiClient.get(base),
  get: ruleId => apiClient.get(`${base}/${encodeURIComponent(ruleId)}`),
  history: ruleId => apiClient.get(`${base}/${encodeURIComponent(ruleId)}/history`),
  update: (ruleId, request) => apiClient.put(`${base}/${encodeURIComponent(ruleId)}`, request),
};
