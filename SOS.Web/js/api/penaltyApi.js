import { apiClient } from "./apiClient.js";

const basePath = "/penalties";

export const penaltyApi = {
  list(params = {}) {
    const query = new URLSearchParams();
    if (params.search) query.set("search", params.search);
    if (params.behaviorId) query.set("behaviorId", params.behaviorId);
    if (params.audience) query.set("audience", params.audience);
    if (params.isActive !== undefined && params.isActive !== null && params.isActive !== "") {
      query.set("isActive", String(params.isActive));
    }
    query.set("pageNumber", String(params.pageNumber ?? 1));
    query.set("pageSize", String(params.pageSize ?? 10));
    return apiClient.get(`${basePath}?${query.toString()}`);
  },

  getById(penaltyId) {
    return apiClient.get(`${basePath}/${encodeURIComponent(penaltyId)}`);
  },

  create(payload) {
    return apiClient.post(basePath, payload);
  },

  update(penaltyId, payload) {
    return apiClient.put(`${basePath}/${encodeURIComponent(penaltyId)}`, payload);
  },

  delete(penaltyId) {
    return apiClient.delete(`${basePath}/${encodeURIComponent(penaltyId)}`);
  },
};
