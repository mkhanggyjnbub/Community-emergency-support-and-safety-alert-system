import { apiClient } from "./apiClient.js";

export const sosApi = {
  getActive: (options) => apiClient.get("/sosrequest/active", options),
  getTracking: (id, options) => apiClient.get(
    `/sosrequest/${encodeURIComponent(id)}/tracking`,
    options,
  ),
};
