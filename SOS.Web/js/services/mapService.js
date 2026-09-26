import { mapApi } from "../api/mapApi.js";

export const mapService = {
  loadMarkers: () => mapApi.getMarkers(),
};
