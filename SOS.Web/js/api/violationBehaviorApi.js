import { apiClient } from "./apiClient.js";

export const violationBehaviorApi = {
  list({ pageNumber = 1, pageSize = 100 } = {}) {
    const query = new URLSearchParams({
      pageNumber: String(pageNumber),
      pageSize: String(pageSize),
      isActive: "true",
    });
    return apiClient.get(`/violation-behaviors?${query.toString()}`);
  },
};
