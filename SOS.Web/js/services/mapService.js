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
};
