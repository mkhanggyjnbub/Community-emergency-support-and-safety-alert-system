import { apiClient } from "./apiClient.js";

export const mapApi = {
  getMarkers: () => apiClient.get("/map/markers"),
};
