import { mapApi } from "../api/mapApi.js";

function normalizePlaces(response) {
  return Array.isArray(response) ? response : [];
}

export const mapService = {
  loadConfiguration() {
    return mapApi.getConfiguration();
  },

  async searchPlaces(query) {
    const normalizedQuery = query.trim();
    if (!normalizedQuery) return [];
    return normalizePlaces(await mapApi.searchPlaces(normalizedQuery));
  },

  async loadPlaceDetail(refId) {
    if (!refId) throw new Error("A place id is required.");
    return mapApi.getPlaceDetail(refId);
  },

  async loadCheckpoints() {
    return normalizePlaces(await mapApi.getCheckpoints());
  },

  async loadOwnedCheckpoints() {
    return normalizePlaces(await mapApi.getOwnedCheckpoints());
  },

  async loadManagedCheckpoints() {
    return normalizePlaces(await mapApi.getManagedCheckpoints());
  },

  async loadPendingCheckpointChangeRequests() {
    return normalizePlaces(await mapApi.getPendingCheckpointChangeRequests());
  },

  saveCheckpoint(checkpointId, request) {
    return checkpointId
      ? mapApi.updateCheckpoint(checkpointId, request)
      : mapApi.createCheckpoint(request);
  },

  deleteCheckpoint(checkpointId) {
    if (!checkpointId) throw new Error("A checkpoint id is required.");
    return mapApi.deleteCheckpoint(checkpointId);
  },

  reviewCheckpointChangeRequest(changeRequestId, approved, reviewNote = null) {
    if (!changeRequestId) throw new Error("A checkpoint change request id is required.");
    return mapApi.reviewCheckpointChangeRequest(changeRequestId, { approved, reviewNote });
  },

  loadCheckpointChangeRequestImage(changeRequestId) {
    if (!changeRequestId) throw new Error("A checkpoint change request id is required.");
    return mapApi.getCheckpointChangeRequestImage(changeRequestId);
  },

  loadCheckpointImage(checkpointId) {
    if (!checkpointId) throw new Error("A checkpoint id is required.");
    return mapApi.getCheckpointImage(checkpointId);
  },
};
