import { apiClient } from "./apiClient.js";

export const mapApi = {
  getConfiguration: () => apiClient.get("/map/configuration"),
  searchPlaces: (query) =>
    apiClient.get(`/map/places/search?query=${encodeURIComponent(query)}`),
  getPlaceDetail: (refId) =>
    apiClient.get(`/map/places/detail?refId=${encodeURIComponent(refId)}`),
  getCheckpoints: () => apiClient.get("/map/checkpoints"),
  getManagedCheckpoints: () => apiClient.get("/map/checkpoints/moderation"),
  createCheckpoint: (request) => apiClient.post("/map/checkpoints/moderation", request),
  updateCheckpoint: (checkpointId, request) =>
    apiClient.put(`/map/checkpoints/${encodeURIComponent(checkpointId)}`, request),
  deleteCheckpoint: (checkpointId) =>
    apiClient.delete(`/map/checkpoints/${encodeURIComponent(checkpointId)}`),
  getCheckpointImage: (checkpointId) =>
    apiClient.getBlob(`/map/checkpoints/${encodeURIComponent(checkpointId)}/image`),
};
