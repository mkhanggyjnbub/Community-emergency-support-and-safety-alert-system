import { apiClient } from "./apiClient.js";

export const mapApi = {
  getConfiguration: () => apiClient.get("/map/configuration"),
  getMapAiAnalysis: (targetType, targetId) =>
    apiClient.get(
      `/map/ai-analysis/${encodeURIComponent(targetType)}/${encodeURIComponent(targetId)}`,
    ),
  searchPlaces: (query) =>
    apiClient.get(`/map/places/search?query=${encodeURIComponent(query)}`),
  getPlaceDetail: (refId) =>
    apiClient.get(`/map/places/detail?refId=${encodeURIComponent(refId)}`),
  reverseGeocode: (latitude, longitude, { signal } = {}) => {
    const params = new URLSearchParams({
      latitude: String(latitude),
      longitude: String(longitude),
    });
    return apiClient.get(`/map/places/reverse?${params.toString()}`, { signal });
  },
  getDirections: ({
    originLatitude,
    originLongitude,
    destinationLatitude,
    destinationLongitude,
    profile = "driving",
  }) => {
    const params = new URLSearchParams({
      originLatitude: String(originLatitude),
      originLongitude: String(originLongitude),
      destinationLatitude: String(destinationLatitude),
      destinationLongitude: String(destinationLongitude),
      profile,
    });
    return apiClient.get(`/map/directions?${params.toString()}`);
  },
  getSafeDirections: ({
    originLatitude,
    originLongitude,
    destinationLatitude,
    destinationLongitude,
    profile = "driving",
  }) => {
    const params = new URLSearchParams({
      originLatitude: String(originLatitude),
      originLongitude: String(originLongitude),
      destinationLatitude: String(destinationLatitude),
      destinationLongitude: String(destinationLongitude),
      profile,
    });
    return apiClient.get(`/map/safe-directions?${params.toString()}`);
  },
  getSubmittedSafetyVerifications: () =>
    apiClient.get("/map/safety-verifications/mine"),
  submitSafetyVerification: (request) =>
    apiClient.post("/map/safety-verifications", request),
  getCheckpoints: () => apiClient.get("/map/checkpoints"),
  getOwnedCheckpoints: () => apiClient.get("/map/checkpoints/mine"),
  getManagedCheckpoints: () => apiClient.get("/map/checkpoints/moderation"),
  getPendingCheckpointChangeRequests: () =>
    apiClient.get("/map/checkpoint-change-requests/moderation"),
  createCheckpoint: (request) => apiClient.post("/map/checkpoints/moderation", request),
  updateCheckpoint: (checkpointId, request) =>
    apiClient.put(`/map/checkpoints/${encodeURIComponent(checkpointId)}`, request),
  deleteCheckpoint: (checkpointId) =>
    apiClient.delete(`/map/checkpoints/${encodeURIComponent(checkpointId)}`),
  reviewCheckpointChangeRequest: (changeRequestId, request) =>
    apiClient.put(
      `/map/checkpoint-change-requests/${encodeURIComponent(changeRequestId)}/review`,
      request,
    ),
  getCheckpointChangeRequestImage: (changeRequestId) =>
    apiClient.getBlob(
      `/map/checkpoint-change-requests/${encodeURIComponent(changeRequestId)}/image`,
    ),
  getCheckpointImage: (checkpointId) =>
    apiClient.getBlob(`/map/checkpoints/${encodeURIComponent(checkpointId)}/image`),
  getDangerousRoutes: () => apiClient.get("/map/dangerous-routes"),
  getOwnedDangerousRoutes: () => apiClient.get("/map/dangerous-routes/mine"),
  getManagedDangerousRoutes: () => apiClient.get("/map/dangerous-routes/moderation"),
  getDangerousRouteImage: (routeId) =>
    apiClient.getBlob(`/map/dangerous-routes/${encodeURIComponent(routeId)}/image`),
  getPendingDangerousRouteChangeRequests: () =>
    apiClient.get("/map/dangerous-route-change-requests/moderation"),
  getPendingDangerousRouteModerationRequests: () =>
    apiClient.get("/map/dangerous-route-requests/moderation"),
  createDangerousRoute: (request) =>
    apiClient.post("/map/dangerous-routes/moderation", request),
  updateDangerousRoute: (routeId, request) =>
    apiClient.put(`/map/dangerous-routes/${encodeURIComponent(routeId)}`, request),
  updateManagedDangerousRoute: (routeId, request) =>
    apiClient.put(`/map/dangerous-routes/${encodeURIComponent(routeId)}/moderation`, request),
  deleteDangerousRoute: (routeId) =>
    apiClient.delete(`/map/dangerous-routes/${encodeURIComponent(routeId)}`),
  reviewDangerousRouteChangeRequest: (changeRequestId, request) =>
    apiClient.put(
      `/map/dangerous-route-change-requests/${encodeURIComponent(changeRequestId)}/review`,
      request,
    ),
  getDangerZones: () => apiClient.get("/map/danger-zones"),
  getManagedDangerZones: () => apiClient.get("/map/danger-zones/moderation"),
  getDangerZoneImage: (zoneId) =>
    apiClient.getBlob(`/map/danger-zones/${encodeURIComponent(zoneId)}/image`),
  createDangerZone: (request) => apiClient.post("/map/danger-zones/moderation", request),
  updateDangerZone: (zoneId, request) =>
    apiClient.put(`/map/danger-zones/${encodeURIComponent(zoneId)}`, request),
  deleteDangerZone: (zoneId) =>
    apiClient.delete(`/map/danger-zones/${encodeURIComponent(zoneId)}`),
};
