import { mapApi } from "../api/mapApi.js?v=20261111.3";

const MAPBOX_REVERSE_GEOCODING_URL = "https://api.mapbox.com/search/geocode/v6/reverse";

function normalizePlaces(response) {
  return Array.isArray(response) ? response : [];
}

export const mapService = {
  loadConfiguration() {
    return mapApi.getConfiguration();
  },

  loadMapAiAnalysis(targetType, targetId) {
    if (!["checkpoint", "dangerous_route"].includes(targetType) || !targetId) {
      throw new TypeError("The AI analysis target is invalid.");
    }
    return mapApi.getMapAiAnalysis(targetType, targetId);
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

  async reverseGeocode(latitude, longitude, accessToken, signal) {
    const normalizedLatitude = Number(latitude);
    const normalizedLongitude = Number(longitude);
    const token = String(accessToken || "").trim();
    if (!Number.isFinite(normalizedLatitude)
        || !Number.isFinite(normalizedLongitude)
        || Math.abs(normalizedLatitude) > 90
        || Math.abs(normalizedLongitude) > 180
        || !token) {
      throw new TypeError("The reverse geocoding request is invalid.");
    }

    const url = new URL(MAPBOX_REVERSE_GEOCODING_URL);
    url.searchParams.set("longitude", String(normalizedLongitude));
    url.searchParams.set("latitude", String(normalizedLatitude));
    url.searchParams.set("access_token", token);
    url.searchParams.set("language", "vi");
    url.searchParams.set("limit", "1");
    const response = await fetch(url, { signal });
    if (!response.ok) throw new Error("Mapbox reverse geocoding is unavailable.");

    const feature = (await response.json())?.features?.[0];
    const properties = feature?.properties;
    const address = properties?.full_address
      || feature?.place_name
      || [properties?.name_preferred || properties?.name, properties?.place_formatted]
        .filter(Boolean).join(", ");
    return String(address || "").trim() || null;
  },

  getDirections(origin, destination) {
    const isValidPoint = (point) =>
      point
      && Number.isFinite(Number(point.latitude))
      && Number.isFinite(Number(point.longitude))
      && Math.abs(Number(point.latitude)) <= 90
      && Math.abs(Number(point.longitude)) <= 180;

    if (!isValidPoint(origin) || !isValidPoint(destination)) {
      throw new TypeError("The route origin or destination is invalid.");
    }

    return mapApi.getDirections({
      originLatitude: Number(origin.latitude),
      originLongitude: Number(origin.longitude),
      destinationLatitude: Number(destination.latitude),
      destinationLongitude: Number(destination.longitude),
      profile: "driving",
    });
  },

  getSafeDirections(origin, destination) {
    const isValidPoint = (point) =>
      point
      && Number.isFinite(Number(point.latitude))
      && Number.isFinite(Number(point.longitude))
      && Math.abs(Number(point.latitude)) <= 90
      && Math.abs(Number(point.longitude)) <= 180;

    if (!isValidPoint(origin) || !isValidPoint(destination)) {
      throw new TypeError("The route origin or destination is invalid.");
    }

    return mapApi.getSafeDirections({
      originLatitude: Number(origin.latitude),
      originLongitude: Number(origin.longitude),
      destinationLatitude: Number(destination.latitude),
      destinationLongitude: Number(destination.longitude),
      profile: "driving",
    });
  },

  async loadSubmittedSafetyVerifications() {
    return normalizePlaces(await mapApi.getSubmittedSafetyVerifications());
  },

  submitSafetyVerification({ targetType, targetId, response, latitude, longitude }) {
    if (!targetType || !targetId || !["dangerous", "safe", "unknown"].includes(response)) {
      throw new TypeError("The safety verification request is invalid.");
    }
    return mapApi.submitSafetyVerification({
      clientResponseId: crypto.randomUUID(),
      targetType,
      targetId,
      response,
      latitude: Number(latitude),
      longitude: Number(longitude),
    });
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

  async loadDangerousRoutes() {
    return normalizePlaces(await mapApi.getDangerousRoutes());
  },

  async loadOwnedDangerousRoutes() {
    return normalizePlaces(await mapApi.getOwnedDangerousRoutes());
  },

  async loadManagedDangerousRoutes() {
    return normalizePlaces(await mapApi.getManagedDangerousRoutes());
  },

  loadDangerousRouteImage(routeId) {
    if (!routeId) throw new Error("A dangerous route id is required.");
    return mapApi.getDangerousRouteImage(routeId);
  },

  async loadPendingDangerousRouteChangeRequests() {
    return normalizePlaces(await mapApi.getPendingDangerousRouteChangeRequests());
  },

  async loadPendingDangerousRouteModerationRequests() {
    return normalizePlaces(await mapApi.getPendingDangerousRouteModerationRequests());
  },

  saveDangerousRoute(routeId, request, managed = false) {
    if (!managed) return mapApi.updateDangerousRoute(routeId, request);
    const form = request instanceof FormData ? request : dangerousRouteFormData(request);
    return routeId
      ? mapApi.updateManagedDangerousRoute(routeId, form)
      : mapApi.createDangerousRoute(form);
  },

  deleteDangerousRoute(routeId) {
    if (!routeId) throw new Error("A dangerous route id is required.");
    return mapApi.deleteDangerousRoute(routeId);
  },

  reviewDangerousRouteChangeRequest(changeRequestId, approved, reviewNote = null) {
    if (!changeRequestId) throw new Error("A dangerous route change request id is required.");
    return mapApi.reviewDangerousRouteChangeRequest(changeRequestId, { approved, reviewNote });
  },

  async loadDangerZones(managed = false) {
    return normalizePlaces(await (managed
      ? mapApi.getManagedDangerZones()
      : mapApi.getDangerZones()));
  },

  saveDangerZone(zoneId, request) {
    const form = new FormData();
    form.append("zoneName", request.zoneName || "");
    form.append("description", request.description || "");
    form.append("boundary", JSON.stringify(request.boundary || []));
    form.append("riskLevel", request.riskLevel || "unknown");
    form.append("status", request.status || "pending");
    form.append("expiresAt", request.expiresAt || "");
    if (request.image instanceof File && request.image.size > 0) {
      form.append("image", request.image, request.image.name);
    }
    return zoneId
      ? mapApi.updateDangerZone(zoneId, form)
      : mapApi.createDangerZone(form);
  },

  loadDangerZoneImage(zoneId) {
    if (!zoneId) throw new Error("A danger zone id is required.");
    return mapApi.getDangerZoneImage(zoneId);
  },

  deleteDangerZone(zoneId) {
    if (!zoneId) throw new Error("A danger zone id is required.");
    return mapApi.deleteDangerZone(zoneId);
  },
};

function dangerousRouteFormData(request) {
  const form = new FormData();
  Object.entries(request || {}).forEach(([key, value]) => {
    form.append(key, key === "pathCoordinates" ? JSON.stringify(value || []) : String(value ?? ""));
  });
  return form;
}
