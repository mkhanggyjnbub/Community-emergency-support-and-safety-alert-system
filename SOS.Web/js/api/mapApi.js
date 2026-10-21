import { apiClient } from "./apiClient.js";

export const mapApi = {
  getConfiguration: () => apiClient.get("/map/configuration"),
  searchPlaces: (query) =>
    apiClient.get(`/map/places/search?query=${encodeURIComponent(query)}`),
  getPlaceDetail: (refId) =>
    apiClient.get(`/map/places/detail?refId=${encodeURIComponent(refId)}`),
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
};
