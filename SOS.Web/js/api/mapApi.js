import { apiClient } from "./apiClient.js";

export const mapApi = {
  getConfiguration: () => apiClient.get("/map/configuration"),
  searchPlaces: (query) =>
    apiClient.get(`/map/places/search?query=${encodeURIComponent(query)}`),
  getPlaceDetail: (refId) =>
    apiClient.get(`/map/places/detail?refId=${encodeURIComponent(refId)}`),
};
