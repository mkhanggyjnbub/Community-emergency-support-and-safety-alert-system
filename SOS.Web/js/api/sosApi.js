import { apiClient } from "./apiClient.js";

export const sosApi = {
  getActive: (options) => apiClient.get("/sosrequest/active", options),
  getMapDetails: (id, options) => apiClient.get(
    `/sosrequest/${encodeURIComponent(id)}/map-details`,
    options,
  ),
  getMonitoring: (options) => apiClient.get("/sosrequest/monitoring", options),
  getAdditionalRescueRequests: (options) => apiClient.get(
    "/dispatcher/rescue-requests/additional-requests",
    options,
  ),
  getTracking: (id, options) => apiClient.get(
    `/sosrequest/${encodeURIComponent(id)}/tracking`,
    options,
  ),
  getSupporterCandidates: (id, options) => apiClient.get(
    `/dispatcher/rescue-requests/${encodeURIComponent(id)}/supporters`,
    options,
  ),
  inviteSupporter: (id, supporterUserId, options) => apiClient.post(
    `/dispatcher/rescue-requests/${encodeURIComponent(id)}/supporter-invitations`,
    { supporterUserId },
    options,
  ),
};
