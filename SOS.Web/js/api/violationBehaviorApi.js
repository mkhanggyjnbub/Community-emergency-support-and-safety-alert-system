import { apiClient } from "./apiClient.js";

const basePath = "/violation-behaviors";

export const violationBehaviorApi = {
  list(params = {}) {
    const query = new URLSearchParams();
    if (params.search) query.set("search", params.search);
    if (params.severity) query.set("severity", params.severity);
    if (params.audience) query.set("audience", params.audience);
    if (params.isActive !== undefined && params.isActive !== null && params.isActive !== "") {
      query.set("isActive", String(params.isActive));
    }
    query.set("pageNumber", String(params.pageNumber ?? 1));
    query.set("pageSize", String(params.pageSize ?? 10));
    return apiClient.get(`${basePath}?${query.toString()}`);
  },

  getById(behaviorId) {
    return apiClient.get(`${basePath}/${encodeURIComponent(behaviorId)}`);
  },

  create(payload) {
    return apiClient.post(basePath, payload);
  },

  update(behaviorId, payload) {
    return apiClient.put(`${basePath}/${encodeURIComponent(behaviorId)}`, payload);
  },

  delete(behaviorId) {
    return apiClient.delete(`${basePath}/${encodeURIComponent(behaviorId)}`);
  },
};
