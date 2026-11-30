import { attachBasicProfilePreview, mapCreatorProfileLoader } from "../components/sosUserProfile.js";
import { reportContextId } from '../utils/reportNavigation.js';
import { mapService } from "../services/mapService.js?v=20261111.3";
import { createReportButton } from "../components/reportForm.js?v=20261119.2";
import { sosService } from "../services/sosService.js";
import { mountSafetyCircleMapOverlay } from "./safetyCircleMapOverlay.js?v=20261112.1";
import { mountDirectionsPlanner, resolveCurrentPosition } from "./directionsPlanner.js?v=20261112.3";
import { createMapComments } from "../components/mapComments.js?v=20261127.3";
import { mountMapDangerAlert } from "../components/mapDangerAlert.js?v=20261125.2";
import { mountMapSafetyVerification } from "../components/mapSafetyVerification.js?v=20261125.5";
import { appendMapAiAnalysis } from "../components/mapAiAnalysis.js?v=20261113.1";
import { confirmAction, showNotice, showToast } from "../components/systemDialog.js";
import { credibilityAccessErrorMessage } from "../utils/credibilityAccessError.js";
import { credibilityService } from "../services/credibilityService.js";
import { avatarDataUrl } from "../utils/avatar.js";

const DEFAULT_CENTER = Object.freeze([109.8, 14.0]);
const DEFAULT_ZOOM = 5;
const LOCATION_ZOOM = 16;
const LOCATION_REQUEST_TIMEOUT_MS = 8_000;
const LOCATION_CACHE_MAX_AGE_MS = 5 * 60_000;
const DEFAULT_SDK_VERSION = "3.30.0";
const CHECKPOINT_MANAGER_ROLES = new Set(["MapModerator"]);
const MAX_CHECKPOINT_IMAGE_BYTES = 10 * 1024 * 1024;
const MAP_LANGUAGE = "en";
const MAP_WORLDVIEW = "VN";
const VIETNAM_MARITIME_LABELS_SOURCE = "vietnam-maritime-labels";
const VIETNAM_ARCHIPELAGO_LABELS_LAYER = "vietnam-archipelago-labels";
const VIETNAM_ISLAND_POINTS_LAYER = "vietnam-island-points";
const VIETNAM_ISLAND_LABELS_LAYER = "vietnam-island-labels";
const EAST_SEA_LABEL_LAYER = "east-sea-label";
const WEBGL_UNAVAILABLE_MESSAGE =
  "This browser cannot start WebGL 2, which is required to display the interactive map. "
  + "Enable hardware acceleration in your browser, restart it, and reload this page. "
  + "If the problem continues, update the browser and graphics driver or open the page in the latest Chrome or Edge.";
const VIETNAM_MARITIME_LABELS = Object.freeze({
  type: "FeatureCollection",
  features: [
    {
      type: "Feature",
      properties: {
        label: "Paracel Islands (Vietnam)",
        kind: "archipelago",
      },
      // Anchor the overview label on an actual island so wheel-zoom stays on land.
      geometry: { type: "Point", coordinates: [111.617, 16.54] },
    },
    {
      type: "Feature",
      properties: {
        label: "Spratly Islands (Vietnam)",
        kind: "archipelago",
      },
      // Nam Yet is used as the overview anchor for the dispersed archipelago.
      geometry: { type: "Point", coordinates: [114.367, 10.183] },
    },
    {
      type: "Feature",
      properties: { label: "EAST SEA", kind: "sea" },
      geometry: { type: "Point", coordinates: [113.3, 13.5] },
    },
    {
      type: "Feature",
      properties: { label: "Pattle Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [111.617, 16.54] },
    },
    {
      type: "Feature",
      properties: { label: "Woody Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [112.339, 16.833] },
    },
    {
      type: "Feature",
      properties: { label: "Lincoln Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [112.733, 16.667] },
    },
    {
      type: "Feature",
      properties: { label: "Triton Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [111.2, 15.783] },
    },
    {
      type: "Feature",
      properties: { label: "Southwest Cay", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.329, 11.429] },
    },
    {
      type: "Feature",
      properties: { label: "Sand Cay", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.478, 10.375] },
    },
    {
      type: "Feature",
      properties: { label: "Namyit Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.367, 10.183] },
    },
    {
      type: "Feature",
      properties: { label: "Sin Cowe Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.33, 9.88] },
    },
    {
      type: "Feature",
      properties: { label: "Spratly Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [111.917, 8.644] },
    },
    {
      type: "Feature",
      properties: { label: "Amboyna Cay", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [112.918, 7.887] },
    },
  ],
});

export async function mountMap(root, session) {
  const elements = getElements(root);
  setLoading(elements, true);

  try {
    const configuration = await mapService.loadConfiguration();
    if (!configuration?.isConfigured) {
      throw new Error(
        "Mapbox access token is not configured. Set Mapbox__AccessToken for SOS.API.",
      );
    }

    await loadMapboxSdk(configuration.sdkVersion);
    ensureMapboxSupport();
    let viewerLocation = null;
    let viewerLocationRequest = null;
    let dangerAlert = null;
    let safetyVerification = null;
    let safetyVerificationAvailableAt = 0;
    const { map, geolocate } = createMap(elements.canvas, configuration, (position) => {
      const latitude = Number(position?.coords?.latitude);
      const longitude = Number(position?.coords?.longitude);
      if (![latitude, longitude].every(Number.isFinite)) return;
      viewerLocation = position;
      const dangerShown = dangerAlert?.checkPosition?.(viewerLocation) === true;
      if (!dangerShown) safetyVerification?.checkPosition?.(viewerLocation);
    });
    await waitForMapLoad(map);
    applyVietnamLocalization(map);
    addVietnamMaritimeLabels(map);
    focusViewerLocationOnEntry(geolocate);

    const state = {
      map,
      lifecycle: new AbortController(),
      intervalIds: [],
      selectedMarker: null,
      selectedRefId: null,
      checkpointMarkers: [],
      sosMarkers: [],
      checkpoints: [],
      canManageCheckpoints: CHECKPOINT_MANAGER_ROLES.has(session?.role),
      canRequestCheckpointChanges: ["Customer", "Supporter"].includes(session?.role),
      activeCheckpointElement: null,
      draftCheckpointMarker: null,
      isPickingCheckpointLocation: false,
      checkpointPreviewUrl: null,
      checkpointFormSequence: 0,
      checkpointLoadSequence: 0,
      dangerousRoutes: [],
      isPickingDangerousRoute: false,
      dangerousRouteDraftPoints: [],
      dangerousRouteDraftMarkers: [],
      dangerousRouteDraftPath: [],
      dangerZones: [],
      isPickingDangerZone: false,
      dangerZoneDraftPoints: [],
      dangerZoneDraftCenter: null,
      dangerZoneDraftRadiusMeters: 500,
      dangerZoneCenterMarker: null,
      dangerZoneImagePreviewUrl: null,
      editingDangerZone: null,
      credibilityAccess: new Map(),
      credibilityScore: null,
      credibilityAccessLoaded: false,
      credibilityAccessError: null,
      resizeObserver: null,
      safetyVerificationDelayTimer: null,
      session,
    };
    state.resizeObserver = observeMapResize(elements.canvas, map);
    const dispose = () => disposeMapPage(state);
    window.addEventListener("pagehide", dispose, {
      once: true,
      signal: state.lifecycle.signal,
    });
    bindDetailPanel(elements, state);
    bindSearch(elements, state);
    state.directionsPlanner = mountDirectionsPlanner(root, map, {
      onOpen: () => closeDetailPanel(elements, state),
    });
    openRequestedDirections(state);
    if (["Customer", "Supporter"].includes(session?.role)) {
      await loadCredibilityAccess(state);
    }
    await initializeCheckpoints(elements, state);
    if (session) await initializeDangerZones(elements, state);
    await initializeDangerousRoutes(elements, state);
    if (["Customer", "Supporter"].includes(session?.role)) {
      dangerAlert = mountMapDangerAlert(root, {
        getCheckpoints: () => state.checkpoints,
        getDangerousRoutes: () => state.dangerousRoutes,
        getDangerZones: () => state.dangerZones,
        userId: session?.userId,
        onOpened: () => {
          safetyVerification?.suspend?.();
        },
        onAcknowledged: () => {
          safetyVerificationAvailableAt = Date.now() + 15_000;
          if (state.safetyVerificationDelayTimer !== null) {
            window.clearTimeout(state.safetyVerificationDelayTimer);
          }
          state.safetyVerificationDelayTimer = window.setTimeout(() => {
            state.safetyVerificationDelayTimer = null;
            safetyVerification?.checkPosition?.(viewerLocation);
          }, 15_000);
        },
      });
      state.dangerAlert = dangerAlert;
      safetyVerification = await mountMapSafetyVerification(root, {
        getCheckpoints: () => state.checkpoints,
        getDangerousRoutes: () => state.dangerousRoutes,
        getDangerZones: () => state.dangerZones,
        onTargetChanged: (result) => refreshSafetyVerificationTarget(elements, state, result),
        canPrompt: () => dangerAlert?.isOpen?.() !== true
          && Date.now() >= safetyVerificationAvailableAt,
      });
      state.safetyVerification = safetyVerification;
      const dangerShown = dangerAlert?.checkPosition?.(viewerLocation) === true;
      if (!dangerShown) safetyVerification?.checkPosition?.(viewerLocation);
      let safetyDataRefreshInFlight = false;
      const refreshSafetyData = async () => {
        if (safetyDataRefreshInFlight || state.lifecycle.signal.aborted) return;
        safetyDataRefreshInFlight = true;
        try {
          await Promise.all([
            loadLatestCheckpoints(elements, state),
            loadLatestDangerousRoutes(elements, state),
            loadLatestDangerZones(elements, state),
          ]);
          const dangerShownAfterRefresh = dangerAlert?.checkPosition?.(viewerLocation) === true;
          if (!dangerShownAfterRefresh) safetyVerification?.checkPosition?.(viewerLocation);
        } finally {
          safetyDataRefreshInFlight = false;
        }
      };
      state.intervalIds.push(window.setInterval(() => {
        void refreshSafetyData();
      }, 10_000));
      window.addEventListener("focus", () => {
        void refreshSafetyData();
      }, { signal: state.lifecycle.signal });
      document.addEventListener("visibilitychange", () => {
        if (document.visibilityState === "visible") void refreshSafetyData();
      }, { signal: state.lifecycle.signal });
    }
    if (!state.canManageCheckpoints) {
      state.intervalIds.push(
        window.setInterval(() => removeExpiredMapItems(elements, state), 30_000),
      );
    }
    const refreshCheckpoints = () => { void loadLatestCheckpoints(elements, state); };
    document.addEventListener("sos:checkpoint-changed", refreshCheckpoints, {
      signal: state.lifecycle.signal,
    });
    document.addEventListener("sos:checkpoint-sync", refreshCheckpoints, {
      signal: state.lifecycle.signal,
    });
    const refreshDangerousRoutes = () => { void loadLatestDangerousRoutes(elements, state); };
    document.addEventListener("sos:dangerous-route-changed", refreshDangerousRoutes, {
      signal: state.lifecycle.signal,
    });
    document.addEventListener("sos:dangerous-route-sync", refreshDangerousRoutes, {
      signal: state.lifecycle.signal,
    });
    document.addEventListener("sos:credibility-changed", () => {
      void loadCredibilityAccess(state);
    }, { signal: state.lifecycle.signal });
    if (["Customer", "Supporter", "Dispatcher"].includes(session?.role)) {
      await initializeActiveSos(state);
    }
    if (["Customer", "Supporter"].includes(session?.role)) {
      state.safetyCircleOverlay = mountSafetyCircleMapOverlay(
        root,
        map,
        session.userId,
        {
          distanceBetween: distanceMeters,
          refreshViewerLocation: async () => {
            if (viewerLocation && Date.now() - viewerLocation.timestamp < 120_000) return;
            if (viewerLocationRequest || !navigator.permissions?.query) return viewerLocationRequest;
            viewerLocationRequest = (async () => {
              try {
                const permission = await navigator.permissions.query({ name: "geolocation" });
                // Opening information must not cause a new permission prompt.
                if (permission.state === "granted") viewerLocation = await resolveCurrentPosition(navigator.geolocation);
              } catch {
                viewerLocation = null;
              }
            })().finally(() => { viewerLocationRequest = null; });
            return viewerLocationRequest;
          },
          getDistance: (location) => {
            if (!viewerLocation || Date.now() - viewerLocation.timestamp >= 120_000) return null;
            return distanceMeters(viewerLocation.coords, location);
          },
        },
      );
    }
    await focusReportedTarget(elements, state);
  } catch (error) {
    const displayError = normalizeMapInitializationError(error);
    console.error("Failed to initialize Mapbox.", error);
    showMapError(elements, displayError.message);
    elements.retryButton.addEventListener("click", () => window.location.reload(), { once: true });
  } finally {
    setLoading(elements, false);
  }
}

function openRequestedDirections(state) {
  const params = new URLSearchParams(window.location.search);
  const latitudeParam = params.get("directionsLat");
  const longitudeParam = params.get("directionsLng");
  if (latitudeParam === null || longitudeParam === null) return;
  const latitude = Number(latitudeParam);
  const longitude = Number(longitudeParam);
  if (!isCoordinate(latitude, longitude)) return;
  const label = params.get("directionsLabel")?.trim() || "SOS location";
  state.directionsPlanner?.setDestination(
    { latitude, longitude },
    label,
    { useCurrentLocation: params.get("directionsAutoStart") === "true" },
  );
  state.map.flyTo({ center: [longitude, latitude], zoom: LOCATION_ZOOM });
}

export function shouldAutoFocusViewerLocation(
  search = window.location.search,
  hash = window.location.hash,
) {
  const params = new URLSearchParams(search);
  const hasDirectionsTarget = params.has("directionsLat")
    && params.has("directionsLng")
    && isCoordinate(params.get("directionsLat"), params.get("directionsLng"));
  return !hasDirectionsTarget && !reportContextId(search, hash);
}

export function focusViewerLocationOnEntry(
  geolocate,
  search = window.location.search,
  hash = window.location.hash,
) {
  if (!shouldAutoFocusViewerLocation(search, hash)) return false;
  geolocate.trigger();
  return true;
}

function disposeMapPage(state) {
  if (state.lifecycle.signal.aborted) return;
  state.lifecycle.abort();
  state.resizeObserver?.disconnect();
  state.intervalIds.forEach((intervalId) => window.clearInterval(intervalId));
  state.intervalIds.length = 0;
  state.directionsPlanner?.dispose?.();
  state.dangerAlert?.dispose?.();
  state.safetyVerification?.dispose?.();
  if (state.safetyVerificationDelayTimer !== null) {
    window.clearTimeout(state.safetyVerificationDelayTimer);
  }
  state.safetyCircleOverlay?.dispose?.();
  state.checkpointMarkers.forEach((marker) => marker.remove());
  state.sosMarkers.forEach((marker) => marker.remove());
  state.map?.remove?.();
}

function observeMapResize(canvas, map) {
  if (typeof ResizeObserver === "undefined") return null;
  let animationFrame = 0;
  const observer = new ResizeObserver(() => {
    window.cancelAnimationFrame(animationFrame);
    animationFrame = window.requestAnimationFrame(() => map.resize());
  });
  observer.observe(canvas);
  return {
    disconnect() {
      observer.disconnect();
      window.cancelAnimationFrame(animationFrame);
    },
  };
}

async function focusReportedTarget(elements, state) {
  const reportId = reportContextId(window.location.search, window.location.hash);
  if (!reportId) return;
  try {
    const { reportService } = await import('../services/reportService.js');
    const target = await reportService.getTarget(reportId);
    if (!target.isAvailable) throw new Error('The reported target is no longer available.');
    const kind = target.type === 'comment' ? target.parentType : target.type;
    const id = target.type === 'comment' ? target.parentId : target.id;
    if (kind === 'checkpoint') {
      const item = state.checkpoints.find(item => item.checkpointId === id);
      if (!item) throw new Error('This checkpoint is not available on the map.');
      showCheckpointDetails(elements, state, item);
    } else if (kind === 'dangerous_route') {
      const item = state.dangerousRoutes.find(item => item.routeId === id);
      if (!item) throw new Error('This route is not available on the map.');
      showDangerousRouteDetails(elements, state, item);
    } else if (kind === 'danger_zone') {
      const item = state.dangerZones.find(item => item.zoneId === id);
      if (!item) throw new Error('This zone is not available on the map.');
      showDangerZoneDetails(elements, state, item);
    } else if (kind === 'sos' && target.latitude != null && target.longitude != null && isCoordinate(target.latitude, target.longitude)) {
      const article = document.createElement('article'); article.className = 'map-detail-card';
      const heading = document.createElement('h2'); heading.textContent = 'Reported SOS';
      const message = document.createElement('p'); message.textContent = target.content || 'SOS request';
      const status = document.createElement('p'); status.textContent = `Status: ${target.status || 'Unknown'}`;
      article.append(heading, message, status); openDetailPanel(elements, article, state);
      new window.mapboxgl.Marker({ color: '#d5342b' }).setLngLat([target.longitude, target.latitude]).addTo(state.map);
      state.map.flyTo({ center: [target.longitude, target.latitude], zoom: 15, padding: detailPanelPadding() });
    } else throw new Error('The reported target cannot be opened on this map.');
    if (target.type === 'comment') {
      const context = document.createElement('section'); context.className = 'reported-comment-context';
      const heading = document.createElement('h3'); heading.textContent = 'Reported comment';
      const text = document.createElement('p'); text.textContent = target.content || 'This comment is unavailable.';
      const status = document.createElement('p'); status.textContent = `Status: ${target.status || 'Unknown'}`;
      context.append(heading, text, status); elements.detailContent.prepend(context);
    }
  } catch (error) {
    const article = document.createElement('article'); article.className = 'map-detail-card';
    const heading = document.createElement('h2'); heading.textContent = 'Reported target';
    const message = document.createElement('p'); message.textContent = error.status === 403
      ? 'You do not have permission to view this reported target.' : error.message || 'Could not open the reported target.';
    article.append(heading, message); openDetailPanel(elements, article, state);
  }
}

function removeExpiredMapItems(elements, state) {
  const now = Date.now();
  const isActive = (item) => !item.expiresAt || Date.parse(item.expiresAt) > now;
  const checkpoints = state.checkpoints.filter(isActive);
  const routes = state.dangerousRoutes.filter(isActive);
  const zones = state.dangerZones.filter(isActive);
  if (checkpoints.length === state.checkpoints.length
      && routes.length === state.dangerousRoutes.length
      && zones.length === state.dangerZones.length) return;
  state.checkpoints = checkpoints;
  state.dangerousRoutes = routes;
  state.dangerZones = zones;
  renderCheckpointMarkers(elements, state, state.checkpoints);
  renderDangerousRoutes(elements, state);
  renderDangerZones(elements, state);
  closeDetailPanel(elements, state);
}

async function refreshSafetyVerificationTarget(elements, state, result) {
  if (result?.targetArchived || result?.targetUnavailable) {
    if (result.targetType === "checkpoint") {
      state.checkpoints = state.checkpoints.filter(
        (item) => item.checkpointId !== result.targetId,
      );
      renderCheckpointMarkers(elements, state, state.checkpoints);
    } else if (result.targetType === "dangerous_route") {
      state.dangerousRoutes = state.dangerousRoutes.filter(
        (item) => item.routeId !== result.targetId,
      );
      renderDangerousRoutes(elements, state);
    } else if (result.targetType === "danger_zone") {
      state.dangerZones = state.dangerZones.filter(
        (item) => item.zoneId !== result.targetId,
      );
      renderDangerZones(elements, state);
    }
    closeDetailPanel(elements, state);
  }

  if (result?.targetType === "checkpoint") {
    await loadLatestCheckpoints(elements, state);
  } else if (result?.targetType === "dangerous_route") {
    await loadLatestDangerousRoutes(elements, state);
  } else if (result?.targetType === "danger_zone") {
    await loadLatestDangerZones(elements, state);
  }
}

async function initializeActiveSos(state) {
  const refresh = async () => {
    try {
      const requests = await sosService.listActiveRequests();
      renderActiveSosMarkers(state, Array.isArray(requests) ? requests : []);
    } catch (error) {
      if (error.status !== 401 && error.status !== 403) {
        console.warn("Active SOS locations could not be refreshed.", error);
      }
    }
  };

  await refresh();
  state.intervalIds.push(window.setInterval(refresh, 15000));
  document.addEventListener("sos:notification-received", refresh, {
    signal: state.lifecycle.signal,
  });
  document.addEventListener("sos:notification-sync", refresh, {
    signal: state.lifecycle.signal,
  });
}

function renderActiveSosMarkers(state, requests) {
  state.sosMarkers.forEach((marker) => marker.remove());
  state.sosMarkers = requests
    .filter((request) => isCoordinate(request.latitude, request.longitude))
    .map((request) => {
      const element = document.createElement("button");
      element.type = "button";
      element.className = "sos-map-marker";
      element.textContent = "SOS";
      element.title = `SOS - ${request.requesterName || "User"}`;
      element.setAttribute("aria-label", element.title);
      const popup = new window.mapboxgl.Popup({
        offset: 28,
        className: "sos-map-popup",
        maxWidth: "320px",
      })
        .setDOMContent(createSosDetailStatus("Loading SOS details..."));
      let detailRequest;
      element.addEventListener("click", async () => {
        popup.setDOMContent(createSosDetailStatus("Loading SOS details..."));
        detailRequest ??= sosService.getMapDetails(request.sosRequestId);
        try {
          popup.setDOMContent(createSosRequestDetails(await detailRequest));
        } catch (error) {
          detailRequest = undefined;
          const message = error?.status === 404
            ? "This SOS is no longer available."
            : "Could not load SOS details. Select the marker to retry.";
          popup.setDOMContent(createSosDetailStatus(message, true));
        }
      });
      return new window.mapboxgl.Marker({ element, anchor: "center" })
        .setLngLat([Number(request.longitude), Number(request.latitude)])
        .setPopup(popup)
        .addTo(state.map);
    });
}

function createSosDetailStatus(message, isError = false) {
  const article = document.createElement("article");
  article.className = "sos-request-details";
  const status = document.createElement("p");
  status.textContent = message;
  if (isError) status.setAttribute("role", "alert");
  article.append(status);
  return article;
}

export function createSosRequestDetails(request) {
  const nameText = String(request?.requesterName || "Unknown sender").trim();
  const phoneText = String(request?.requesterPhoneNumber || "Not provided").trim();
  const imageUrl = String(
    request?.sosImageUrl || request?.requesterAvatarUrl || avatarDataUrl(nameText),
  ).trim();
  const article = document.createElement("article");
  article.className = "sos-request-details";

  const image = document.createElement("img");
  image.className = "sos-request-details__image";
  image.src = imageUrl;
  image.alt = `Image for ${nameText}`;
  image.addEventListener("error", () => {
    image.src = avatarDataUrl(nameText);
  }, { once: true });

  const details = document.createElement("dl");
  details.className = "sos-request-details__list";
  appendDetailRow(details, "Sender", nameText || "Unknown sender");
  appendDetailRow(details, "Contact phone", phoneText || "Not provided");
  article.append(image, details);
  return article;
}

function getElements(root) {
  return {
    canvas: root.querySelector("#emergency-map"),
    loading: root.querySelector("[data-map-loading]"),
    error: root.querySelector("[data-map-error]"),
    retryButton: root.querySelector("[data-map-retry]"),
    searchForm: root.querySelector("[data-map-search-form]"),
    searchInput: root.querySelector("[data-map-search-input]"),
    searchButton: root.querySelector("[data-map-search-button]"),
    clearSearchButton: root.querySelector("[data-map-clear-search]"),
    searchStatus: root.querySelector("[data-map-search-status]"),
    searchResults: root.querySelector("[data-map-search-results]"),
    checkpointManagement: root.querySelector("[data-checkpoint-management]"),
    checkpointList: root.querySelector("[data-checkpoint-list]"),
    checkpointStatus: root.querySelector("[data-checkpoint-status]"),
    checkpointForm: root.querySelector("[data-checkpoint-form]"),
    newCheckpointButton: root.querySelector("[data-checkpoint-new]"),
    cancelCheckpointButton: root.querySelector("[data-checkpoint-cancel]"),
    checkpointTools: root.querySelector("[data-checkpoint-tools]"),
    pickCheckpointButton: root.querySelector("[data-checkpoint-pick]"),
    pickCheckpointHint: root.querySelector("[data-checkpoint-pick-hint]"),
    cancelPickCheckpointButton: root.querySelector("[data-checkpoint-pick-cancel]"),
    checkpointDialog: root.querySelector("[data-checkpoint-dialog]"),
    checkpointDialogTitle: root.querySelector("[data-checkpoint-dialog-title]"),
    checkpointDialogLocation: root.querySelector("[data-checkpoint-dialog-location]"),
    checkpointDialogCloseButton: root.querySelector("[data-checkpoint-dialog-close]"),
    checkpointFormStatus: root.querySelector("[data-checkpoint-form-status]"),
    checkpointAccess: root.querySelector("[data-checkpoint-access]"),
    checkpointImageInput: root.querySelector("[data-checkpoint-image]"),
    checkpointImagePreview: root.querySelector("[data-checkpoint-image-preview]"),
    checkpointImagePreviewImage: root.querySelector("[data-checkpoint-image-preview-img]"),
    checkpointImageName: root.querySelector("[data-checkpoint-image-name]"),
    checkpointImageNote: root.querySelector("[data-checkpoint-image-note]"),
    createMenuButton: root.querySelector("[data-map-create-menu]"),
    createOptions: root.querySelector("[data-map-create-options]"),
    pickDangerousRouteButton: root.querySelector("[data-dangerous-route-pick]"),
    dangerousRoutePickHint: root.querySelector("[data-dangerous-route-pick-hint]"),
    dangerousRoutePickMessage: root.querySelector("[data-dangerous-route-pick-message]"),
    cancelDangerousRoutePickButton: root.querySelector("[data-dangerous-route-pick-cancel]"),
    dangerousRouteDialog: root.querySelector("[data-dangerous-route-dialog]"),
    dangerousRouteDialogTitle: root.querySelector("[data-dangerous-route-dialog-title]"),
    dangerousRouteDialogLocation: root.querySelector("[data-dangerous-route-dialog-location]"),
    dangerousRouteDialogCloseButton: root.querySelector("[data-dangerous-route-dialog-close]"),
    dangerousRouteFormStatus: root.querySelector("[data-dangerous-route-form-status]"),
    dangerousRouteAccess: root.querySelector("[data-dangerous-route-access]"),
    dangerousRouteForm: root.querySelector("[data-dangerous-route-form]"),
    dangerousRouteImageNote: root.querySelector("[data-dangerous-route-image-note]"),
    dangerousRouteCancelButton: root.querySelector("[data-dangerous-route-cancel]"),
    pickDangerZoneButton: root.querySelector("[data-danger-zone-pick]"),
    dangerZoneDialog: root.querySelector("[data-danger-zone-dialog]"),
    dangerZoneDialogTitle: root.querySelector("[data-danger-zone-dialog-title]"),
    dangerZoneBoundarySummary: root.querySelector("[data-danger-zone-boundary-summary]"),
    dangerZoneFormStatus: root.querySelector("[data-danger-zone-form-status]"),
    dangerZoneForm: root.querySelector("[data-danger-zone-form]"),
    dangerZoneDialogCloseButton: root.querySelector("[data-danger-zone-dialog-close]"),
    dangerZoneRedrawButton: root.querySelector("[data-danger-zone-redraw]"),
    dangerZoneCancelButton: root.querySelector("[data-danger-zone-cancel]"),
    dangerZoneRadiusInput: root.querySelector("[data-danger-zone-radius]"),
    dangerZoneRadiusOutput: root.querySelector("[data-danger-zone-radius-output]"),
    dangerZoneImageInput: root.querySelector("[data-danger-zone-image]"),
    dangerZoneImagePreview: root.querySelector("[data-danger-zone-image-preview]"),
    dangerZoneImagePreviewImage: root.querySelector("[data-danger-zone-image-preview-img]"),
    dangerZoneImageName: root.querySelector("[data-danger-zone-image-name]"),
    detailPanel: root.querySelector("[data-map-detail-panel]"),
    detailContent: root.querySelector("[data-map-detail-content]"),
    detailCloseButton: root.querySelector("[data-map-detail-close]"),
  };
}

function bindDetailPanel(elements, state) {
  elements.detailCloseButton.addEventListener("click", () => {
    closeDetailPanel(elements, state);
    state.map.easeTo({ padding: { top: 0, right: 0, bottom: 0, left: 0 }, duration: 350 });
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && elements.detailPanel.classList.contains("is-open")) {
      closeDetailPanel(elements, state);
      state.map.easeTo({ padding: { top: 0, right: 0, bottom: 0, left: 0 }, duration: 350 });
      elements.canvas.focus({ preventScroll: true });
    }
  }, { signal: state.lifecycle.signal });
}

async function initializeCheckpoints(elements, state) {
  const publicCheckpoints = await mapService.loadCheckpoints();
  state.checkpoints = state.canRequestCheckpointChanges
    ? mergeCheckpoints(publicCheckpoints, await mapService.loadOwnedCheckpoints())
    : publicCheckpoints;
  renderCheckpointMarkers(elements, state, state.checkpoints);

  if (!state.canManageCheckpoints) {
    if (state.canRequestCheckpointChanges) {
      bindCheckpointManagement(elements, state);
    }
    return;
  }

  if (elements.newCheckpointButton) elements.newCheckpointButton.disabled = true;
  if (elements.checkpointStatus) {
    elements.checkpointStatus.textContent = "Loading checkpoint management data...";
  }
  try {
    state.checkpoints = await mapService.loadManagedCheckpoints();
    state.canManageCheckpoints = true;
    elements.checkpointTools.hidden = false;
    if (elements.newCheckpointButton) elements.newCheckpointButton.disabled = false;
    if (elements.checkpointStatus) elements.checkpointStatus.textContent = "";
    bindCheckpointManagement(elements, state);
    renderCheckpointManagement(elements, state);
    renderCheckpointMarkers(elements, state, state.checkpoints);
  } catch (error) {
    if (elements.checkpointStatus) {
      elements.checkpointStatus.textContent =
        `Unable to load checkpoint management data (HTTP ${error.status || "error"}).`;
    }
    if (error.status !== 401 && error.status !== 403) {
      console.warn("Checkpoint moderation data could not be loaded.", error);
    }
  }
}

async function loadLatestCheckpoints(elements, state) {
  const sequence = ++state.checkpointLoadSequence;
  try {
    let checkpoints;
    if (state.canManageCheckpoints) {
      checkpoints = await mapService.loadManagedCheckpoints();
    } else {
      const publicCheckpoints = await mapService.loadCheckpoints();
      checkpoints = state.canRequestCheckpointChanges
        ? mergeCheckpoints(publicCheckpoints, await mapService.loadOwnedCheckpoints())
        : publicCheckpoints;
    }
    if (sequence !== state.checkpointLoadSequence) return;
    state.checkpoints = checkpoints;
    renderCheckpointMarkers(elements, state, checkpoints);
    if (state.canManageCheckpoints) renderCheckpointManagement(elements, state);
    if (elements.checkpointStatus) elements.checkpointStatus.textContent = "";
  } catch (error) {
    if (sequence !== state.checkpointLoadSequence) return;
    if (elements.checkpointStatus) {
      elements.checkpointStatus.textContent =
        `Unable to refresh checkpoints (HTTP ${error.status || "error"}).`;
    }
  }
}

function renderCheckpointMarkers(elements, state, checkpoints) {
  state.checkpointMarkers.forEach((marker) => marker.remove());
  state.checkpointMarkers = checkpoints
    .filter((checkpoint) => isCoordinate(checkpoint.latitude, checkpoint.longitude))
    .map((checkpoint) => {
      const markerElement = createCheckpointMarkerElement(checkpoint);
      markerElement.addEventListener("click", () => {
        state.activeCheckpointElement?.classList.remove("is-active");
        markerElement.classList.add("is-active");
        state.activeCheckpointElement = markerElement;
        showCheckpointDetails(elements, state, checkpoint);
      });
      return new window.mapboxgl.Marker({ element: markerElement, anchor: "bottom" })
        .setLngLat([Number(checkpoint.longitude), Number(checkpoint.latitude)])
        .addTo(state.map);
    });
}

function createCheckpointMarkerElement(checkpoint) {
  const marker = document.createElement("button");
  marker.type = "button";
  marker.className = "checkpoint-marker";
  marker.dataset.risk = checkpoint.riskLevel || "unknown";
  marker.dataset.status = checkpoint.status || "approved";
  marker.setAttribute("aria-label", `View checkpoint ${checkpoint.checkpointName || "details"}`);
  marker.title = checkpoint.checkpointName || "Checkpoint";

  const icon = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  icon.setAttribute("viewBox", "0 0 24 24");
  icon.setAttribute("aria-hidden", "true");
  const pin = document.createElementNS("http://www.w3.org/2000/svg", "path");
  pin.setAttribute(
    "d",
    "M12 2.25a7 7 0 0 0-7 7c0 5.25 5.54 10.83 6.37 11.63a.9.9 0 0 0 1.26 0C13.46 20.08 19 14.5 19 9.25a7 7 0 0 0-7-7Z",
  );
  pin.setAttribute("fill", "currentColor");
  const center = document.createElementNS("http://www.w3.org/2000/svg", "circle");
  center.setAttribute("cx", "12");
  center.setAttribute("cy", "9.25");
  center.setAttribute("r", "2.15");
  center.setAttribute("fill", "white");
  center.setAttribute("stroke", "none");
  icon.append(pin, center);
  marker.append(icon);
  return marker;
}

export function appendMapReportAction(container, session, status, target) {
  const normalizedStatus = status?.toLowerCase();
  if (normalizedStatus === "pending") {
    const notice = document.createElement("p");
    notice.className = "map-detail-card__description";
    notice.textContent = "This item is awaiting moderation. For reference only. Reporting is available after approval.";
    container.append(notice);
  } else if (normalizedStatus === "approved") {
    const button = createReportButton(target, session, { sidebar: true });
    if (button) container.append(button);
  }
}

function showCheckpointDetails(elements, state, checkpoint) {
  const article = document.createElement("article");
  article.className = "map-detail-card";
  const eyebrow = document.createElement("p");
  eyebrow.className = "map-detail-card__eyebrow";
  eyebrow.textContent = "Community checkpoint";
  const title = document.createElement("h2");
  title.className = "map-detail-card__title";
  title.textContent = checkpoint.checkpointName || "Checkpoint";
  article.append(eyebrow, title);

  const badges = document.createElement("div");
  badges.className = "map-detail-card__badges";
  badges.append(
    createDetailBadge(checkpoint.status || "approved", `status-${checkpoint.status || "approved"}`),
    createDetailBadge(`${checkpoint.riskLevel || "unknown"} risk`, `risk-${checkpoint.riskLevel || "unknown"}`),
    createDetailBadge(
      checkpoint.visibility || "public",
      `visibility-${checkpoint.visibility || "public"}`,
    ),
  );
  article.append(badges);
  appendMapReportAction(article, state.session, checkpoint.status, {
    targetType: "checkpoint", targetId: checkpoint.checkpointId, name: checkpoint.checkpointName,
  });

  const media = document.createElement("div");
  media.className = "map-detail-card__media";
  if (checkpoint.imageUrl) {
    media.classList.add("is-loading");
    media.textContent = "Loading checkpoint photo…";
    mapService
      .loadCheckpointImage(checkpoint.checkpointId)
      .then((blob) => {
        const objectUrl = URL.createObjectURL(blob);
        const image = document.createElement("img");
        image.alt = `Photo of ${title.textContent}`;
        image.onload = () => URL.revokeObjectURL(objectUrl);
        image.src = objectUrl;
        media.classList.remove("is-loading");
        media.replaceChildren(image);
      })
      .catch(() => {
        media.classList.remove("is-loading");
        media.textContent = "No checkpoint photo is available.";
      });
  } else {
    media.classList.add("is-empty");
    media.textContent = "No checkpoint photo is available.";
  }
  article.append(media);

  const description = document.createElement("p");
  description.className = "map-detail-card__description";
  description.textContent = checkpoint.description || "No description was provided.";
  article.append(description);
  const details = document.createElement("dl");
  details.className = "map-detail-card__details";
  [
    ["Created by", createMapCreatorPreview(checkpoint, "checkpoint", checkpoint.checkpointId, state.session)],
    ["Created", formatDetailDate(checkpoint.createdAt)],
    ["Last updated", formatDetailDate(checkpoint.updatedAt || checkpoint.createdAt)],
  ].forEach(([labelText, valueText]) => {
    if (!valueText) return;
    appendDetailRow(details, labelText, valueText);
  });
  article.append(details);
  if (state.canManageCheckpoints && checkpoint.status?.toLowerCase() === "pending") {
    appendMapAiAnalysis(article, "checkpoint", checkpoint.checkpointId, { hideNotApplicable: true });
  }

  const canChangeOwnedCheckpoint = state.canRequestCheckpointChanges
    && checkpoint.isOwnedByCurrentUser
    && checkpoint.status === "approved"
    && checkpoint.pendingChangeStatus !== "pending";
  if (state.canManageCheckpoints || canChangeOwnedCheckpoint) {
    const actions = document.createElement("div");
    actions.className = "map-detail-card__actions";

    const edit = document.createElement("button");
    edit.type = "button";
    edit.className = "map-button map-button--secondary";
    edit.textContent = "Edit checkpoint";
    edit.addEventListener("click", () => {
      openCheckpointForm(elements, state, checkpoint);
      closeDetailPanel(elements, state);
    });

    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "map-button map-button--danger";
    remove.textContent = "Delete checkpoint";
    remove.addEventListener("click", async () => {
      edit.disabled = true;
      remove.disabled = true;
      await deleteCheckpoint(elements, state, checkpoint);
      if (state.checkpoints.some((item) => item.checkpointId === checkpoint.checkpointId)) {
        edit.disabled = false;
        remove.disabled = false;
      }
    });

    actions.append(edit, remove);
    article.append(actions);
  }
  if (checkpoint.status?.toLowerCase() === "approved" || state.canManageCheckpoints) {
    article.append(createMapComments("checkpoint", checkpoint.checkpointId, state.session, commentAccessOptions(state)));
  }
  openDetailPanel(elements, article, state);
  state.map.flyTo({
    center: [Number(checkpoint.longitude), Number(checkpoint.latitude)],
    zoom: Math.max(state.map.getZoom(), 14),
    essential: true,
    padding: detailPanelPadding(),
  });
}

function createDetailBadge(text, modifier) {
  const badge = document.createElement("span");
  badge.className = `map-detail-badge ${modifier}`;
  badge.textContent = text;
  return badge;
}

function createMapCreatorPreview(item, type, id, session) {
  if (!item.createdBy) return null;
  const trigger = document.createElement("button");
  trigger.type = "button";
  trigger.className = "basic-profile-name";
  trigger.textContent = item.createdBy;
  return attachBasicProfilePreview(trigger, {
    fullName: item.createdBy,
    avatarUrl: item.creatorAvatarUrl,
    role: item.creatorRole,
  }, mapCreatorProfileLoader(type, id, session));
}

function appendDetailRow(details, labelText, valueText) {
  const row = document.createElement("div");
  const label = document.createElement("dt");
  label.textContent = labelText;
  const value = document.createElement("dd");
  value.append(valueText ?? "");
  row.append(label, value);
  details.append(row);
}

function formatDetailDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? ""
    : new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" }).format(date);
}

function expirationInputValue(value) {
  const date = value ? new Date(value) : null;
  if (!date || Number.isNaN(date.getTime())) return "";
  const local = new Date(date.getTime() - date.getTimezoneOffset() * 60_000);
  return local.toISOString().slice(0, 16);
}

function expirationIsoValue(value) {
  const text = String(value || "").trim();
  if (!text) return null;
  const date = new Date(text);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}

function validateFutureExpiration(form, statusElement) {
  const input = form.elements.expiresAt;
  const expiresAt = expirationIsoValue(input?.value);
  if (!expiresAt) return null;
  if (Date.parse(expiresAt) <= Date.now()) {
    const message = "Expiration time must be in the future.";
    statusElement.textContent = message;
    input.focus();
    input.reportValidity();
    return false;
  }
  return expiresAt;
}

function bindCheckpointManagement(elements, state) {
  const startPicking = () => {
    if (!ensureFeatureAccess(state, "CHECKPOINT_CREATE", "create checkpoints")) return;
    beginCheckpointPicking(elements, state);
  };
  elements.newCheckpointButton?.addEventListener("click", startPicking);
  elements.pickCheckpointButton.addEventListener("click", startPicking);
  elements.createMenuButton?.addEventListener("click", () => {
    const open = elements.createOptions.hidden;
    elements.createOptions.hidden = !open;
    elements.createMenuButton.setAttribute("aria-expanded", String(open));
  });
  elements.cancelPickCheckpointButton.addEventListener("click", () => {
    cancelCheckpointPicking(elements, state);
  });
  elements.cancelCheckpointButton.addEventListener("click", () => {
    closeCheckpointForm(elements, state);
  });
  elements.checkpointDialogCloseButton.addEventListener("click", () => {
    closeCheckpointForm(elements, state);
  });
  elements.checkpointImageInput.addEventListener("change", () => {
    const [file] = elements.checkpointImageInput.files || [];
    if (!file) {
      clearCheckpointImagePreview(elements, state);
      return;
    }
    const validationMessage = validateCheckpointImage(file);
    if (validationMessage) {
      elements.checkpointFormStatus.textContent = validationMessage;
      elements.checkpointImageInput.value = "";
      clearCheckpointImagePreview(elements, state);
      return;
    }
    elements.checkpointFormStatus.textContent = "";
    showCheckpointImagePreview(elements, state, file, file.name, "New photo selected");
  });
  state.map.on("click", (event) => {
    if (!state.isPickingCheckpointLocation) return;
    const latitude = Number(event.lngLat.lat.toFixed(6));
    const longitude = Number(event.lngLat.lng.toFixed(6));
    finishCheckpointPicking(elements, state, latitude, longitude);
  });
  document.addEventListener("keydown", (event) => {
    if (event.key !== "Escape") return;
    if (!elements.checkpointDialog.hidden) {
      closeCheckpointForm(elements, state);
    } else if (state.isPickingCheckpointLocation) {
      cancelCheckpointPicking(elements, state);
    }
  }, { signal: state.lifecycle.signal });
  elements.checkpointForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const form = new FormData(elements.checkpointForm);
    const checkpointId = String(form.get("checkpointId") || "");
    if (!checkpointId && !state.canManageCheckpoints) {
      elements.checkpointFormStatus.textContent =
        "New checkpoints can only be submitted from the mobile app.";
      return;
    }
    const image = form.get("image");
    if (!checkpointId && state.canManageCheckpoints
        && (!(image instanceof File) || image.size <= 0)) {
      elements.checkpointFormStatus.textContent = "A checkpoint photo is required.";
      return;
    }
    if (image instanceof File && image.size > 0) {
      const validationMessage = validateCheckpointImage(image);
      if (validationMessage) {
        elements.checkpointFormStatus.textContent = validationMessage;
        return;
      }
    }
    const visibility = String(form.get("visibility") || "public");
    const expiresAt = validateFutureExpiration(
      elements.checkpointForm,
      elements.checkpointFormStatus,
    );
    if (expiresAt === false) return;
    const request = new FormData();
    request.append("checkpointName", String(form.get("checkpointName") || "").trim());
    request.append("description", String(form.get("description") || "").trim());
    if (expiresAt) request.append("expiresAt", expiresAt);
    if (state.canManageCheckpoints) {
      request.append("latitude", String(form.get("latitude") || ""));
      request.append("longitude", String(form.get("longitude") || ""));
      request.append("riskLevel", String(form.get("riskLevel") || "unknown"));
      request.append("visibility", visibility);
      if (state.canManageCheckpoints) request.append("status", String(form.get("status") || "pending"));
      if (image instanceof File && image.size > 0) request.append("image", image, image.name);
    }
    elements.checkpointFormStatus.textContent = "";
    setCheckpointFormDisabled(elements, true);
    try {
      await mapService.saveCheckpoint(checkpointId, request);
      if (!state.canManageCheckpoints) await loadCredibilityAccess(state);
      closeCheckpointForm(elements, state);
      if (state.canManageCheckpoints) {
        if (elements.checkpointStatus) elements.checkpointStatus.textContent = "Checkpoint saved.";
        state.checkpoints = await mapService.loadManagedCheckpoints();
        renderCheckpointManagement(elements, state);
      } else {
        await loadLatestCheckpoints(elements, state);
        const access = state.credibilityAccess.get("CHECKPOINT_UPDATE");
        const directPrivateUpdate = visibility === "private" && access?.requiresReview !== true;
        await showNotice({
          title: directPrivateUpdate ? "Checkpoint updated" : "Update submitted",
          message: directPrivateUpdate
            ? "Your private checkpoint was updated."
            : "Your checkpoint update was sent for moderator approval.",
          tone: "success",
        });
      }
      closeDetailPanel(elements, state);
      renderCheckpointMarkers(elements, state, state.checkpoints);
    } catch (error) {
      elements.checkpointFormStatus.textContent = credibilityAccessErrorMessage(error) || error.message
        || `Unable to save checkpoint (HTTP ${error.status || "error"}).`;
    } finally {
      setCheckpointFormDisabled(elements, false);
    }
  });
}

async function initializeDangerZones(elements, state) {
  state.dangerZones = await mapService.loadDangerZones(state.canManageCheckpoints);
  renderDangerZones(elements, state);
  if (!state.canManageCheckpoints) return;
  bindDangerZoneManagement(elements, state);
}

async function loadLatestDangerZones(elements, state) {
  try {
    state.dangerZones = await mapService.loadDangerZones(state.canManageCheckpoints);
    renderDangerZones(elements, state);
  } catch {
    // Keep the last confirmed zones while REST synchronization is unavailable.
  }
}

function renderDangerZones(elements, state) {
  const data = {
    type: "FeatureCollection",
    features: state.dangerZones
      .filter((zone) => Array.isArray(zone.boundary) && zone.boundary.length >= 4)
      .map((zone) => ({
        type: "Feature",
        properties: {
          zoneId: zone.zoneId,
          riskLevel: zone.riskLevel || "unknown",
          status: zone.status || "approved",
        },
        geometry: {
          type: "Polygon",
          coordinates: [zone.boundary.map((point) => [Number(point.longitude), Number(point.latitude)])],
        },
      })),
  };
  const source = state.map.getSource("danger-zones");
  if (source) {
    source.setData(data);
    return;
  }
  state.map.addSource("danger-zones", { type: "geojson", data });
  state.map.addLayer({
    id: "danger-zones-fill",
    type: "fill",
    source: "danger-zones",
    paint: {
      "fill-color": ["match", ["get", "riskLevel"], "critical", "#7f1d1d", "high", "#dc2626", "medium", "#f59e0b", "low", "#2563eb", "#64748b"],
      "fill-opacity": ["case", ["==", ["get", "status"], "approved"], 0.28, 0.12],
    },
  });
  state.map.addLayer({
    id: "danger-zones-outline",
    type: "line",
    source: "danger-zones",
    paint: {
      "line-color": ["match", ["get", "riskLevel"], "critical", "#7f1d1d", "high", "#dc2626", "medium", "#f59e0b", "low", "#2563eb", "#64748b"],
      "line-width": 3,
    },
  });
  state.map.on("click", "danger-zones-fill", (event) => {
    if (state.isPickingCheckpointLocation || state.isPickingDangerousRoute || state.isPickingDangerZone
        || state.directionsPlanner?.isPicking) return;
    const zoneId = event.features?.[0]?.properties?.zoneId;
    const zone = state.dangerZones.find((item) => item.zoneId === zoneId);
    if (zone) showDangerZoneDetails(elements, state, zone);
  });
  state.map.on("mouseenter", "danger-zones-fill", () => { state.map.getCanvas().style.cursor = "pointer"; });
  state.map.on("mouseleave", "danger-zones-fill", () => { state.map.getCanvas().style.cursor = ""; });
}

function showDangerZoneDetails(elements, state, zone) {
  const article = document.createElement("article");
  article.className = "map-detail-card";
  const eyebrow = document.createElement("p");
  eyebrow.className = "map-detail-card__eyebrow";
  eyebrow.textContent = "Danger zone";
  const title = document.createElement("h2");
  title.className = "map-detail-card__title";
  title.textContent = zone.zoneName || "Danger zone";
  const badges = document.createElement("div");
  badges.className = "map-detail-card__badges";
  badges.append(
    createDetailBadge(zone.status || "approved", `status-${zone.status || "approved"}`),
    createDetailBadge(`${zone.riskLevel || "unknown"} risk`, `risk-${zone.riskLevel || "unknown"}`),
  );
  const description = document.createElement("p");
  description.className = "map-detail-card__description";
  description.textContent = zone.description || "No description was provided.";
  const details = document.createElement("dl");
  details.className = "map-detail-card__details";
  [
    ["Created by", createMapCreatorPreview(zone, "danger_zone", zone.zoneId, state.session)],
    ["Created", formatDetailDate(zone.createdAt)],
    ["Last updated", formatDetailDate(zone.updatedAt || zone.createdAt)],
    ["Active until", zone.expiresAt ? formatDetailDate(zone.expiresAt) : "Turned off manually"],
  ].forEach(([labelText, valueText]) => {
    if (!valueText) return;
    appendDetailRow(details, labelText, valueText);
  });
  article.append(eyebrow, title, badges);
  appendMapReportAction(article, state.session, zone.status, {
    targetType: "danger_zone", targetId: zone.zoneId, name: zone.zoneName,
  });
  const media = document.createElement("div");
  media.className = "map-detail-card__media";
  media.textContent = "Loading image...";
  article.append(media);
  mapService.loadDangerZoneImage(zone.zoneId).then((blob) => {
    if (!media.isConnected) return;
    const objectUrl = URL.createObjectURL(blob);
    const image = document.createElement("img");
    image.alt = `Image for ${zone.zoneName || "danger zone"}`;
    image.onload = () => URL.revokeObjectURL(objectUrl);
    image.src = objectUrl;
    media.replaceChildren(image);
  }).catch(() => media.remove());
  article.append(description, details);
  if (state.canManageCheckpoints) {
    const actions = document.createElement("div");
    actions.className = "map-detail-card__actions";
    const edit = document.createElement("button");
    edit.type = "button";
    edit.className = "map-button map-button--secondary";
    edit.textContent = "Edit zone";
    edit.addEventListener("click", () => beginDangerZoneCircle(elements, state, zone));
    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "map-button map-button--danger";
    remove.textContent = "Delete zone";
    remove.addEventListener("click", async () => {
      if (!await confirmAction({
        title: "Delete this danger zone?",
        message: zone.zoneName || "This danger zone will be permanently removed.",
        detail: "Map users will no longer see this warning area. This action cannot be undone.",
        confirmLabel: "Delete danger zone",
      })) return;
      remove.disabled = true;
      remove.textContent = "Deleting...";
      try {
        await mapService.deleteDangerZone(zone.zoneId);
        const zonesAfterDelete = await mapService.loadDangerZones(true);
        if (zonesAfterDelete.some((item) => item.zoneId === zone.zoneId)) {
          throw new Error("The server did not delete this danger zone. Restart the API and try again.");
        }
        state.dangerZones = zonesAfterDelete;
        closeDetailPanel(elements, state);
        renderDangerZones(elements, state);
        showToast({
          title: "Danger zone deleted",
          message: "The warning area has been removed from the community map.",
        });
      } catch (error) {
        await showNotice({ title: "Danger zone not deleted", message: error.message || `Unable to delete danger zone (HTTP ${error.status || "error"}).`, tone: "danger" });
        remove.disabled = false;
        remove.textContent = "Delete zone";
      }
    });
    actions.append(edit, remove);
    article.append(actions);
  }
  if (zone.status?.toLowerCase() === "approved" || state.canManageCheckpoints) {
    article.append(createMapComments("danger_zone", zone.zoneId, state.session, commentAccessOptions(state)));
  }
  openDetailPanel(elements, article, state);
  focusDangerZone(state, zone);
}

function bindDangerZoneManagement(elements, state) {
  elements.pickDangerZoneButton?.addEventListener("click", () => beginDangerZoneCircle(elements, state, null));
  elements.dangerZoneDialogCloseButton?.addEventListener("click", () => closeDangerZoneForm(elements, state));
  elements.dangerZoneCancelButton?.addEventListener("click", () => closeDangerZoneForm(elements, state));
  elements.dangerZoneRedrawButton?.addEventListener("click", () => {
    const center = state.map.getCenter();
    setDangerZoneCircle(
      elements,
      state,
      { latitude: Number(center.lat.toFixed(6)), longitude: Number(center.lng.toFixed(6)) },
      500,
    );
  });
  elements.dangerZoneRadiusInput?.addEventListener("input", () => {
    const radius = Number(elements.dangerZoneRadiusInput.value);
    if (!Number.isFinite(radius)) return;
    setDangerZoneCircle(elements, state, state.dangerZoneDraftCenter, radius);
  });
  elements.dangerZoneImageInput?.addEventListener("change", () => {
    const [file] = elements.dangerZoneImageInput.files || [];
    if (!file) {
      clearDangerZoneImagePreview(elements, state);
      return;
    }
    const error = validateCheckpointImage(file);
    if (error) {
      elements.dangerZoneFormStatus.textContent = error;
      elements.dangerZoneImageInput.value = "";
      clearDangerZoneImagePreview(elements, state);
      return;
    }
    showDangerZoneImagePreview(elements, state, file, file.name);
  });
  state.map.on("click", (event) => {
    if (!state.isPickingDangerZone) return;
    setDangerZoneCircle(elements, state, {
      latitude: Number(event.lngLat.lat.toFixed(6)),
      longitude: Number(event.lngLat.lng.toFixed(6)),
    }, state.dangerZoneDraftRadiusMeters);
  });
  elements.dangerZoneForm?.addEventListener("submit", async (event) => {
    event.preventDefault();
    const form = new FormData(elements.dangerZoneForm);
    const zoneId = String(form.get("zoneId") || "");
    const selectedImage = form.get("image");
    if (!zoneId && (!(selectedImage instanceof File) || selectedImage.size <= 0)) {
      elements.dangerZoneFormStatus.textContent = "A danger zone image is required.";
      return;
    }
    const boundary = state.dangerZoneDraftPoints;
    if (!boundary || boundary.length < 3) {
      elements.dangerZoneFormStatus.textContent = "Choose a valid circle position and radius.";
      return;
    }
    const expiresAt = validateFutureExpiration(
      elements.dangerZoneForm,
      elements.dangerZoneFormStatus,
    );
    if (expiresAt === false) return;
    const request = {
      zoneName: String(form.get("zoneName") || "").trim(),
      description: String(form.get("description") || "").trim() || null,
      boundary,
      riskLevel: String(form.get("riskLevel") || "unknown"),
      status: String(form.get("status") || "pending"),
      expiresAt,
      image: selectedImage,
    };
    elements.dangerZoneFormStatus.textContent = "Saving danger zone...";
    elements.dangerZoneForm.querySelectorAll("button, input, textarea, select")
      .forEach((control) => { control.disabled = true; });
    try {
      await mapService.saveDangerZone(zoneId, request);
      state.dangerZones = await mapService.loadDangerZones(true);
      closeDangerZoneForm(elements, state);
      closeDetailPanel(elements, state);
      renderDangerZones(elements, state);
    } catch (error) {
      elements.dangerZoneFormStatus.textContent = error.message
        || `Unable to save danger zone (HTTP ${error.status || "error"}).`;
    } finally {
      elements.dangerZoneForm.querySelectorAll("button, input, textarea, select")
        .forEach((control) => { control.disabled = false; });
    }
  });
}

function beginDangerZoneCircle(elements, state, zone) {
  state.directionsPlanner?.close();
  cancelCheckpointPicking(elements, state);
  if (state.isPickingDangerousRoute) cancelDangerousRoutePicking(elements, state);
  state.editingDangerZone = zone;
  state.isPickingDangerZone = true;
  elements.createOptions.hidden = true;
  elements.createMenuButton?.setAttribute("aria-expanded", "false");
  closeDetailPanel(elements, state);
  const circle = zone ? circleFromBoundary(zone.boundary) : null;
  const mapCenter = state.map.getCenter();
  setDangerZoneCircle(
    elements,
    state,
    circle?.center || {
      latitude: Number(mapCenter.lat.toFixed(6)),
      longitude: Number(mapCenter.lng.toFixed(6)),
    },
    circle?.radiusMeters || 500,
  );
  openDangerZoneForm(elements, state, zone);
}

function cancelDangerZonePicking(elements, state) {
  state.isPickingDangerZone = false;
  state.dangerZoneDraftPoints = [];
  state.dangerZoneDraftCenter = null;
  state.editingDangerZone = null;
  state.dangerZoneCenterMarker?.remove();
  state.dangerZoneCenterMarker = null;
  const source = state.map.getSource("danger-zone-draft");
  source?.setData({ type: "FeatureCollection", features: [] });
}

function openDangerZoneForm(elements, state, zone) {
  state.editingDangerZone = zone;
  elements.dangerZoneForm.reset();
  clearDangerZoneImagePreview(elements, state);
  elements.dangerZoneForm.elements.zoneId.value = zone?.zoneId || "";
  elements.dangerZoneForm.elements.zoneName.value = zone?.zoneName || "";
  elements.dangerZoneForm.elements.description.value = zone?.description || "";
  elements.dangerZoneForm.elements.riskLevel.value = zone?.riskLevel || "unknown";
  elements.dangerZoneForm.elements.status.value = zone?.status || "pending";
  elements.dangerZoneImageInput.required = !zone;
  elements.dangerZoneForm.elements.expiresAt.min = expirationInputValue(new Date(Date.now() + 60_000));
  elements.dangerZoneForm.elements.expiresAt.value = expirationInputValue(zone?.expiresAt);
  updateDangerZoneCircleFields(elements, state);
  elements.dangerZoneDialogTitle.textContent = zone ? "Edit danger zone" : "New danger zone";
  elements.dangerZoneFormStatus.textContent = "";
  elements.dangerZoneDialog.hidden = false;
  if (zone) {
    mapService.loadDangerZoneImage(zone.zoneId).then((blob) => {
      if (elements.dangerZoneDialog.hidden || elements.dangerZoneImageInput.files?.length) return;
      showDangerZoneImagePreview(elements, state, blob, "Current danger zone image");
    }).catch(() => {});
  }
}

function closeDangerZoneForm(elements, state) {
  elements.dangerZoneDialog.hidden = true;
  elements.dangerZoneFormStatus.textContent = "";
  clearDangerZoneImagePreview(elements, state);
  cancelDangerZonePicking(elements, state);
}

function showDangerZoneImagePreview(elements, state, value, name) {
  clearDangerZoneImagePreview(elements, state);
  state.dangerZoneImagePreviewUrl = URL.createObjectURL(value);
  elements.dangerZoneImagePreviewImage.src = state.dangerZoneImagePreviewUrl;
  elements.dangerZoneImageName.textContent = name;
  elements.dangerZoneImagePreview.hidden = false;
}

function clearDangerZoneImagePreview(elements, state) {
  if (state.dangerZoneImagePreviewUrl) URL.revokeObjectURL(state.dangerZoneImagePreviewUrl);
  state.dangerZoneImagePreviewUrl = null;
  elements.dangerZoneImagePreviewImage?.removeAttribute("src");
  if (elements.dangerZoneImageName) elements.dangerZoneImageName.textContent = "";
  if (elements.dangerZoneImagePreview) elements.dangerZoneImagePreview.hidden = true;
}

function setDangerZoneCircle(elements, state, center, radiusMeters) {
  if (!center || !isCoordinate(center.latitude, center.longitude)) return;
  const radius = Math.min(10000, Math.max(100, Math.round(Number(radiusMeters) / 100) * 100));
  state.dangerZoneDraftCenter = center;
  state.dangerZoneDraftRadiusMeters = radius;
  state.dangerZoneDraftPoints = createCircleBoundary(center, radius);
  renderDangerZoneCircleDraft(state);
  updateDangerZoneCircleFields(elements, state);
}

function renderDangerZoneCircleDraft(state) {
  const data = {
    type: "FeatureCollection",
    features: [{
      type: "Feature",
      properties: {},
      geometry: {
        type: "Polygon",
        coordinates: [state.dangerZoneDraftPoints.map((point) => [point.longitude, point.latitude])],
      },
    }],
  };
  if (!state.map.getSource("danger-zone-draft")) {
    state.map.addSource("danger-zone-draft", { type: "geojson", data });
    state.map.addLayer({
      id: "danger-zone-draft-fill",
      type: "fill",
      source: "danger-zone-draft",
      paint: { "fill-color": "#f59e0b", "fill-opacity": 0.22 },
    });
    state.map.addLayer({
      id: "danger-zone-draft-outline",
      type: "line",
      source: "danger-zone-draft",
      paint: { "line-color": "#d97706", "line-width": 3 },
    });
  } else {
    state.map.getSource("danger-zone-draft").setData(data);
  }
  if (!state.dangerZoneCenterMarker) {
    state.dangerZoneCenterMarker = new window.mapboxgl.Marker({ color: "#d97706", draggable: true })
      .setLngLat([state.dangerZoneDraftCenter.longitude, state.dangerZoneDraftCenter.latitude])
      .addTo(state.map);
    state.dangerZoneCenterMarker.on("dragend", () => {
      const position = state.dangerZoneCenterMarker.getLngLat();
      const elements = state.dangerZoneElements;
      if (elements) setDangerZoneCircle(elements, state, {
        latitude: Number(position.lat.toFixed(6)),
        longitude: Number(position.lng.toFixed(6)),
      }, state.dangerZoneDraftRadiusMeters);
    });
  } else {
    state.dangerZoneCenterMarker.setLngLat([
      state.dangerZoneDraftCenter.longitude,
      state.dangerZoneDraftCenter.latitude,
    ]);
  }
}

function updateDangerZoneCircleFields(elements, state) {
  if (!state.dangerZoneDraftCenter) return;
  state.dangerZoneElements = elements;
  elements.dangerZoneForm.elements.centerLatitude.value = state.dangerZoneDraftCenter.latitude;
  elements.dangerZoneForm.elements.centerLongitude.value = state.dangerZoneDraftCenter.longitude;
  elements.dangerZoneRadiusInput.value = String(state.dangerZoneDraftRadiusMeters);
  elements.dangerZoneRadiusOutput.textContent = formatDistance(state.dangerZoneDraftRadiusMeters);
  elements.dangerZoneBoundarySummary.textContent = `Circle radius: ${formatDistance(state.dangerZoneDraftRadiusMeters)}. Click the map or drag the marker to reposition it.`;
}

function createCircleBoundary(center, radiusMeters, pointCount = 64) {
  const earthRadius = 6371000;
  const angularDistance = radiusMeters / earthRadius;
  const latitude = center.latitude * Math.PI / 180;
  const longitude = center.longitude * Math.PI / 180;
  return Array.from({ length: pointCount + 1 }, (_, index) => {
    const bearing = 2 * Math.PI * index / pointCount;
    const pointLatitude = Math.asin(
      Math.sin(latitude) * Math.cos(angularDistance)
      + Math.cos(latitude) * Math.sin(angularDistance) * Math.cos(bearing),
    );
    const pointLongitude = longitude + Math.atan2(
      Math.sin(bearing) * Math.sin(angularDistance) * Math.cos(latitude),
      Math.cos(angularDistance) - Math.sin(latitude) * Math.sin(pointLatitude),
    );
    return {
      latitude: Number((pointLatitude * 180 / Math.PI).toFixed(6)),
      longitude: Number((pointLongitude * 180 / Math.PI).toFixed(6)),
    };
  });
}

function circleFromBoundary(boundary) {
  const points = Array.isArray(boundary) ? boundary.slice(0, -1) : [];
  if (points.length < 3) return null;
  const center = {
    latitude: points.reduce((sum, point) => sum + Number(point.latitude), 0) / points.length,
    longitude: points.reduce((sum, point) => sum + Number(point.longitude), 0) / points.length,
  };
  const radiusMeters = points.reduce(
    (sum, point) => sum + distanceMeters(center, point),
    0,
  ) / points.length;
  return { center, radiusMeters: Math.min(10000, Math.max(100, radiusMeters)) };
}

function distanceMeters(first, second) {
  const radians = (value) => value * Math.PI / 180;
  const latitudeDelta = radians(second.latitude - first.latitude);
  const longitudeDelta = radians(second.longitude - first.longitude);
  const a = Math.sin(latitudeDelta / 2) ** 2
    + Math.cos(radians(first.latitude)) * Math.cos(radians(second.latitude))
    * Math.sin(longitudeDelta / 2) ** 2;
  return 6371000 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
}

function formatDistance(meters) {
  return meters >= 1000 ? `${(meters / 1000).toFixed(1)} km` : `${Math.round(meters)} m`;
}

function focusDangerZone(state, zone) {
  const points = zone.boundary || [];
  if (points.length === 0) return;
  const bounds = points.reduce(
    (result, point) => result.extend([Number(point.longitude), Number(point.latitude)]),
    new window.mapboxgl.LngLatBounds(),
  );
  state.map.fitBounds(bounds, { padding: detailPanelPadding(), maxZoom: 16 });
}

async function initializeDangerousRoutes(elements, state) {
  const publicRoutes = await mapService.loadDangerousRoutes();
  state.dangerousRoutes = state.canManageCheckpoints
    ? await mapService.loadManagedDangerousRoutes()
    : state.canRequestCheckpointChanges
      ? mergeDangerousRoutes(publicRoutes, await mapService.loadOwnedDangerousRoutes())
      : publicRoutes;
  renderDangerousRoutes(elements, state);
  if (!state.canManageCheckpoints && !state.canRequestCheckpointChanges) return;
  bindDangerousRouteManagement(elements, state);
}

async function loadLatestDangerousRoutes(elements, state) {
  try {
    const publicRoutes = await mapService.loadDangerousRoutes();
    state.dangerousRoutes = state.canManageCheckpoints
      ? await mapService.loadManagedDangerousRoutes()
      : state.canRequestCheckpointChanges
        ? mergeDangerousRoutes(publicRoutes, await mapService.loadOwnedDangerousRoutes())
        : publicRoutes;
    renderDangerousRoutes(elements, state);
  } catch {
    // Keep the last confirmed routes while REST synchronization is unavailable.
  }
}

function renderDangerousRoutes(elements, state) {
  const data = {
    type: "FeatureCollection",
    features: state.dangerousRoutes.map((route) => ({
      type: "Feature",
      properties: { routeId: route.routeId, riskLevel: route.riskLevel, status: route.status },
      geometry: {
        type: "LineString",
        coordinates: Array.isArray(route.pathCoordinates) && route.pathCoordinates.length >= 2
          ? route.pathCoordinates.map((point) => [Number(point.longitude), Number(point.latitude)])
          : [
              [Number(route.startLongitude), Number(route.startLatitude)],
              [Number(route.endLongitude), Number(route.endLatitude)],
            ],
      },
    })),
  };
  const endpointData = {
    type: "FeatureCollection",
    features: state.dangerousRoutes.flatMap((route) => [
      {
        type: "Feature",
        properties: { routeId: route.routeId, riskLevel: route.riskLevel, status: route.status },
        geometry: { type: "Point", coordinates: [Number(route.startLongitude), Number(route.startLatitude)] },
      },
      {
        type: "Feature",
        properties: { routeId: route.routeId, riskLevel: route.riskLevel, status: route.status },
        geometry: { type: "Point", coordinates: [Number(route.endLongitude), Number(route.endLatitude)] },
      },
    ]),
  };
  if (state.map.getSource("dangerous-routes")) {
    state.map.getSource("dangerous-routes").setData(data);
    state.map.getSource("dangerous-route-endpoints")?.setData(endpointData);
    return;
  }
  state.map.addSource("dangerous-routes", { type: "geojson", data });
  state.map.addSource("dangerous-route-endpoints", { type: "geojson", data: endpointData });
  state.map.addLayer({
    id: "dangerous-routes-line",
    type: "line",
    source: "dangerous-routes",
    paint: {
      "line-width": 6,
      "line-opacity": ["case", ["==", ["get", "status"], "approved"], 0.82, 0.5],
      "line-color": ["match", ["get", "riskLevel"], "critical", "#7f1d1d", "high", "#dc2626", "medium", "#f59e0b", "low", "#2563eb", "#64748b"],
    },
  });
  state.map.addLayer({
    id: "dangerous-route-endpoints",
    type: "circle",
    source: "dangerous-route-endpoints",
    paint: {
      "circle-radius": 7,
      "circle-color": ["match", ["get", "riskLevel"], "critical", "#7f1d1d", "high", "#dc2626", "medium", "#f59e0b", "low", "#2563eb", "#64748b"],
      "circle-stroke-color": "#ffffff",
      "circle-stroke-width": 3,
      "circle-opacity": ["case", ["==", ["get", "status"], "approved"], 1, 0.72],
    },
  });
  state.map.on("click", "dangerous-routes-line", (event) => {
    if (state.isPickingCheckpointLocation || state.isPickingDangerousRoute || state.isPickingDangerZone
        || state.directionsPlanner?.isPicking) return;
    const point = event.point;
    const hitFeatures = state.map.queryRenderedFeatures(
      [[point.x - 8, point.y - 8], [point.x + 8, point.y + 8]],
      { layers: ["dangerous-routes-line"] },
    );
    const routeIds = [...new Set(hitFeatures.map((feature) => feature.properties?.routeId).filter(Boolean))];
    const routes = routeIds
      .map((routeId) => state.dangerousRoutes.find((item) => item.routeId === routeId))
      .filter(Boolean);
    if (routes.length === 1) {
      showDangerousRouteDetails(elements, state, routes[0]);
    } else if (routes.length > 1) {
      showDangerousRoutePicker(elements, state, routes);
    }
  });
  state.map.on("mouseenter", "dangerous-routes-line", () => { state.map.getCanvas().style.cursor = "pointer"; });
  state.map.on("mouseleave", "dangerous-routes-line", () => { state.map.getCanvas().style.cursor = ""; });
}

function showDangerousRoutePicker(elements, state, routes) {
  const article = document.createElement("article");
  article.className = "map-detail-card dangerous-route-picker";
  const hero = document.createElement("header");
  hero.className = "dangerous-route-picker__hero";
  const heroIcon = document.createElement("span");
  heroIcon.className = "dangerous-route-picker__hero-icon";
  heroIcon.textContent = "!";
  heroIcon.setAttribute("aria-hidden", "true");
  const heroCopy = document.createElement("div");
  heroCopy.className = "dangerous-route-picker__hero-copy";
  const eyebrow = document.createElement("p");
  eyebrow.className = "map-detail-card__eyebrow";
  eyebrow.textContent = "Dangerous routes";
  const heading = document.createElement("h2");
  heading.className = "map-detail-card__title";
  heading.textContent = `${routes.length} dangerous routes overlap here`;
  const description = document.createElement("p");
  description.className = "map-detail-card__description";
  description.textContent = "Select a route to view its details.";
  const count = document.createElement("span");
  count.className = "dangerous-route-picker__count";
  count.textContent = `${routes.length} routes`;
  heroCopy.append(eyebrow, heading, description);
  hero.append(heroIcon, heroCopy, count);
  const list = document.createElement("div");
  list.className = "dangerous-route-picker__list";
  routes.forEach((route) => {
    const disclosure = document.createElement("details");
    disclosure.className = "dangerous-route-picker__item";
    const summary = document.createElement("summary");
    summary.className = "dangerous-route-picker__summary";
    const label = document.createElement("span");
    label.className = "dangerous-route-picker__label";
    const name = document.createElement("strong");
    name.textContent = route.routeName || "Dangerous route";
    const meta = document.createElement("span");
    meta.className = "dangerous-route-picker__meta";
    const riskLevel = String(route.riskLevel || "unknown").toLowerCase();
    const risk = document.createElement("span");
    risk.className = `dangerous-route-picker__badge dangerous-route-picker__badge--${["low", "medium", "high"].includes(riskLevel) ? riskLevel : "unknown"}`;
    risk.textContent = `${riskLevel} risk`;
    const status = document.createElement("span");
    status.className = "dangerous-route-picker__badge dangerous-route-picker__badge--status";
    status.textContent = route.status || "unknown";
    meta.append(risk, status);
    const affordance = document.createElement("span");
    affordance.className = "dangerous-route-picker__affordance";
    affordance.textContent = "View details";
    const arrow = document.createElement("span");
    arrow.className = "dangerous-route-picker__arrow";
    arrow.setAttribute("aria-hidden", "true");
    const detail = document.createElement("div");
    detail.className = "dangerous-route-picker__detail";
    const action = document.createElement("span");
    action.className = "dangerous-route-picker__summary-action";
    action.append(affordance, arrow);
    label.append(name, meta);
    summary.append(label, action);
    disclosure.append(summary, detail);
    disclosure.addEventListener("toggle", () => {
      if (!disclosure.open) return;
      list.querySelectorAll("details[open]").forEach((item) => {
        if (item !== disclosure) item.open = false;
      });
      if (!detail.hasChildNodes()) appendDangerousRouteDetailContent(detail, elements, state, route);
      focusDangerousRoute(state, route);
    });
    list.append(disclosure);
  });
  article.append(hero, list);
  openDetailPanel(elements, article, state);
}

function showDangerousRouteDetails(elements, state, route) {
  const article = document.createElement("article");
  article.className = "map-detail-card";
  const eyebrow = document.createElement("p");
  eyebrow.className = "map-detail-card__eyebrow";
  eyebrow.textContent = "Dangerous route";
  const title = document.createElement("h2");
  title.className = "map-detail-card__title";
  title.textContent = route.routeName || "Dangerous route";
  article.append(eyebrow, title);
  appendMapReportAction(article, state.session, route.status, {
    targetType: "dangerous_route", targetId: route.routeId, name: route.routeName,
  });
  appendDangerousRouteDetailContent(article, elements, state, route);
  openDetailPanel(elements, article, state);
  focusDangerousRoute(state, route);
}

function appendDangerousRouteDetailContent(container, elements, state, route) {
  const badges = document.createElement("div");
  badges.className = "map-detail-card__badges";
  badges.append(
    createDetailBadge(route.status, `status-${route.status}`),
    createDetailBadge(`${route.riskLevel} risk`, `risk-${route.riskLevel}`),
    createDetailBadge(route.visibility || "public", `visibility-${route.visibility || "public"}`),
  );
  const description = document.createElement("p");
  description.className = "map-detail-card__description";
  description.textContent = route.description || "No description was provided.";
  const details = document.createElement("dl");
  details.className = "map-detail-card__details";
  [
    ["Created by", createMapCreatorPreview(route, "dangerous_route", route.routeId, state.session)],
    ["Created", formatDetailDate(route.createdAt)],
    ["Last updated", formatDetailDate(route.updatedAt || route.createdAt)],
    ["Active until", route.expiresAt ? formatDetailDate(route.expiresAt) : "Turned off manually"],
  ].forEach(([labelText, valueText]) => {
    if (!valueText) return;
    appendDetailRow(details, labelText, valueText);
  });
  container.append(badges);
  if (route.imageUrl) {
    const media = document.createElement("div");
    media.className = "map-detail-card__media";
    media.textContent = "Loading photo...";
    mapService.loadDangerousRouteImage(route.routeId).then((blob) => {
      if (!container.isConnected) return;
      const objectUrl = URL.createObjectURL(blob);
      const image = document.createElement("img");
      image.alt = `Photo submitted for ${route.routeName || "dangerous route"}`;
      image.onload = () => URL.revokeObjectURL(objectUrl);
      image.src = objectUrl;
      media.replaceChildren(image);
    }).catch(() => { media.textContent = "Photo unavailable"; });
    container.append(media);
  }
  container.append(description, details);
  if (state.canManageCheckpoints && route.status?.toLowerCase() === "pending") {
    appendMapAiAnalysis(container, "dangerous_route", route.routeId, { hideNotApplicable: true });
  }
  const canChange = state.canManageCheckpoints || (state.canRequestCheckpointChanges
    && route.isOwnedByCurrentUser && route.status === "approved" && route.pendingChangeStatus !== "pending");
  if (canChange) {
    const actions = document.createElement("div");
    actions.className = "map-detail-card__actions";
    const edit = document.createElement("button");
    edit.type = "button"; edit.className = "map-button map-button--secondary"; edit.textContent = "Edit route";
    edit.addEventListener("click", () => { openDangerousRouteForm(elements, state, route); closeDetailPanel(elements, state); });
    const remove = document.createElement("button");
    remove.type = "button"; remove.className = "map-button map-button--danger"; remove.textContent = "Delete route";
    remove.addEventListener("click", () => deleteDangerousRoute(elements, state, route));
    actions.append(edit, remove); container.append(actions);
  }
  if (route.status?.toLowerCase() === "approved" || state.canManageCheckpoints) {
    container.append(createMapComments("dangerous_route", route.routeId, state.session, commentAccessOptions(state)));
  }
}

function focusDangerousRoute(state, route) {
  state.map.fitBounds([
    [Number(route.startLongitude), Number(route.startLatitude)],
    [Number(route.endLongitude), Number(route.endLatitude)],
  ], { padding: detailPanelPadding(), maxZoom: 16 });
}

function bindDangerousRouteManagement(elements, state) {
  elements.pickDangerousRouteButton.addEventListener("click", () => beginDangerousRoutePicking(elements, state));
  elements.cancelDangerousRoutePickButton.addEventListener("click", () => cancelDangerousRoutePicking(elements, state));
  elements.dangerousRouteDialogCloseButton.addEventListener("click", () => closeDangerousRouteForm(elements, state));
  elements.dangerousRouteCancelButton.addEventListener("click", () => closeDangerousRouteForm(elements, state));
  state.map.on("click", async (event) => {
    if (!state.isPickingDangerousRoute) return;
    const point = { latitude: Number(event.lngLat.lat.toFixed(6)), longitude: Number(event.lngLat.lng.toFixed(6)) };
    state.dangerousRouteDraftPoints.push(point);
    const marker = new window.mapboxgl.Marker({ color: "#dc2626" })
      .setLngLat([point.longitude, point.latitude]).addTo(state.map);
    state.dangerousRouteDraftMarkers.push(marker);
    if (state.dangerousRouteDraftPoints.length === 1) {
      elements.dangerousRoutePickMessage.textContent = "Click the second point to complete the dangerous route.";
      return;
    }
    const [start, end] = state.dangerousRouteDraftPoints;
    elements.dangerousRoutePickMessage.textContent = "Calculating a route that follows roads...";
    try {
      state.dangerousRouteDraftPath = await loadRoadPath(start, end);
      renderDangerousRouteDraft(state);
    } catch (error) {
      elements.dangerousRoutePickMessage.textContent = error.message || "No drivable route was found between these points.";
      state.dangerousRouteDraftMarkers.pop()?.remove();
      state.dangerousRouteDraftPoints.pop();
      return;
    }
    state.isPickingDangerousRoute = false;
    elements.dangerousRoutePickHint.hidden = true;
    state.map.getCanvas().classList.remove("is-picking-checkpoint");
    openDangerousRouteForm(elements, state, null, { start, end });
  });
  elements.dangerousRouteForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const data = new FormData(elements.dangerousRouteForm);
    const routeId = String(data.get("routeId") || "");
    if (!routeId && !state.canManageCheckpoints) {
      elements.dangerousRouteFormStatus.textContent =
        "New dangerous routes can only be submitted from the mobile app.";
      return;
    }
    const selectedImage = data.get("image");
    if (!routeId && state.canManageCheckpoints
        && (!(selectedImage instanceof File) || selectedImage.size <= 0)) {
      elements.dangerousRouteFormStatus.textContent = "A dangerous route photo is required.";
      return;
    }
    if (selectedImage instanceof File && selectedImage.size > 0) {
      const validationMessage = validateCheckpointImage(selectedImage);
      if (validationMessage) {
        elements.dangerousRouteFormStatus.textContent = validationMessage;
        return;
      }
    }
    const visibility = state.canManageCheckpoints
      ? String(data.get("visibility") || "public")
      : String(state.dangerousRoutes.find((route) => route.routeId === routeId)?.visibility || "public");
    const expiresAt = validateFutureExpiration(
      elements.dangerousRouteForm,
      elements.dangerousRouteFormStatus,
    );
    if (expiresAt === false) return;
    const request = {
      routeName: String(data.get("routeName") || "").trim(),
      description: String(data.get("description") || "").trim() || null,
      startLatitude: Number(data.get("startLatitude")), startLongitude: Number(data.get("startLongitude")),
      endLatitude: Number(data.get("endLatitude")), endLongitude: Number(data.get("endLongitude")),
      riskLevel: String(data.get("riskLevel") || "unknown"),
      status: state.canManageCheckpoints ? String(data.get("status") || "pending") : "pending",
      visibility: state.canManageCheckpoints ? visibility : undefined,
      expiresAt,
      pathCoordinates: routeId
        ? state.dangerousRoutes.find((route) => route.routeId === routeId)?.pathCoordinates
        : state.dangerousRouteDraftPath,
    };
    let payload = request;
    if (state.canManageCheckpoints) {
      payload = new FormData();
      Object.entries(request).forEach(([key, value]) => {
        payload.append(key, key === "pathCoordinates" ? JSON.stringify(value || []) : String(value ?? ""));
      });
      if (selectedImage instanceof File && selectedImage.size > 0) {
        payload.append("image", selectedImage, selectedImage.name);
      }
    }
    setDangerousRouteFormDisabled(elements, true);
    elements.dangerousRouteFormStatus.textContent = "";
    try {
      await mapService.saveDangerousRoute(routeId, payload, state.canManageCheckpoints);
      if (!state.canManageCheckpoints) await loadCredibilityAccess(state);
      closeDangerousRouteForm(elements, state);
      const publicRoutes = await mapService.loadDangerousRoutes();
      state.dangerousRoutes = state.canManageCheckpoints ? await mapService.loadManagedDangerousRoutes()
        : mergeDangerousRoutes(publicRoutes, await mapService.loadOwnedDangerousRoutes());
      renderDangerousRoutes(elements, state);
      const access = state.credibilityAccess.get(routeId ? "DANGEROUS_ROUTE_UPDATE" : "DANGEROUS_ROUTE_CREATE");
      const directPrivateChange = !state.canManageCheckpoints && visibility === "private" && access?.requiresReview !== true;
      await showNotice({
        title: state.canManageCheckpoints || directPrivateChange ? "Dangerous route saved" : "Route submitted",
        message: state.canManageCheckpoints
          ? "Dangerous route saved."
          : directPrivateChange
            ? `Your private dangerous route was ${routeId ? "updated" : "created"}.`
            : `Your dangerous route ${routeId ? "update" : "submission"} was sent for moderator approval.`,
        tone: "success",
      });
    } catch (error) {
      elements.dangerousRouteFormStatus.textContent = credibilityAccessErrorMessage(error)
        || error.message
        || `Unable to save dangerous route (HTTP ${error.status || "error"}).`;
    } finally { setDangerousRouteFormDisabled(elements, false); }
  });
}

function beginDangerousRoutePicking(elements, state) {
  if (!ensureFeatureAccess(state, "DANGEROUS_ROUTE_CREATE", "create dangerous routes")) return;
  if (!state.canManageCheckpoints) return;
  state.directionsPlanner?.close();
  closeDangerousRouteForm(elements, state);
  cancelCheckpointPicking(elements, state);
  if (state.isPickingDangerZone) cancelDangerZonePicking(elements, state);
  state.isPickingDangerousRoute = true;
  state.dangerousRouteDraftPoints = [];
  state.dangerousRouteDraftPath = [];
  elements.createOptions.hidden = true;
  elements.dangerousRoutePickMessage.textContent = "Click the first point of the dangerous route.";
  elements.dangerousRoutePickHint.hidden = false;
  state.map.getCanvas().classList.add("is-picking-checkpoint");
}

function cancelDangerousRoutePicking(elements, state) {
  state.isPickingDangerousRoute = false;
  state.dangerousRouteDraftPoints = [];
  state.dangerousRouteDraftPath = [];
  state.dangerousRouteDraftMarkers.forEach((marker) => marker.remove());
  state.dangerousRouteDraftMarkers = [];
  clearDangerousRouteDraft(state);
  elements.dangerousRoutePickHint.hidden = true;
  state.map.getCanvas().classList.remove("is-picking-checkpoint");
}

async function loadRoadPath(start, end) {
  const route = await mapService.getDirections(start, end);
  const coordinatesJson = route?.geometry?.coordinates;
  if (!Array.isArray(coordinatesJson) || coordinatesJson.length < 2) {
    throw new Error("No drivable route was found between these points.");
  }
  return coordinatesJson.map(([longitude, latitude]) => ({ latitude, longitude }));
}

function renderDangerousRouteDraft(state) {
  const data = {
    type: "Feature",
    properties: {},
    geometry: {
      type: "LineString",
      coordinates: state.dangerousRouteDraftPath.map((point) => [point.longitude, point.latitude]),
    },
  };
  const source = state.map.getSource("dangerous-route-draft");
  if (source) {
    source.setData(data);
    return;
  }
  state.map.addSource("dangerous-route-draft", { type: "geojson", data });
  state.map.addLayer({
    id: "dangerous-route-draft",
    type: "line",
    source: "dangerous-route-draft",
    paint: { "line-color": "#dc2626", "line-width": 7, "line-opacity": 0.9 },
  });
}

function clearDangerousRouteDraft(state) {
  const source = state.map.getSource("dangerous-route-draft");
  if (source) source.setData({ type: "FeatureCollection", features: [] });
}

function openDangerousRouteForm(elements, state, route = null, points = null) {
  if (!state.canManageCheckpoints
      && !ensureFeatureAccess(state, route ? "DANGEROUS_ROUTE_UPDATE" : "DANGEROUS_ROUTE_CREATE", route ? "update dangerous routes" : "create dangerous routes")) {
    return;
  }
  const form = elements.dangerousRouteForm;
  form.reset();
  form.elements.routeId.value = route?.routeId || "";
  form.elements.routeName.value = route?.routeName || "";
  form.elements.description.value = route?.description || "";
  form.elements.startLatitude.value = route?.startLatitude ?? points?.start.latitude ?? "";
  form.elements.startLongitude.value = route?.startLongitude ?? points?.start.longitude ?? "";
  form.elements.endLatitude.value = route?.endLatitude ?? points?.end.latitude ?? "";
  form.elements.endLongitude.value = route?.endLongitude ?? points?.end.longitude ?? "";
  form.elements.riskLevel.value = route?.riskLevel || "unknown";
  form.elements.status.value = route?.status || "pending";
  form.elements.visibility.value = route?.visibility || "public";
  form.elements.image.required = state.canManageCheckpoints && !route;
  form.elements.expiresAt.min = expirationInputValue(new Date(Date.now() + 60_000));
  form.elements.expiresAt.value = expirationInputValue(route?.expiresAt);
  renderFeatureAccessNotice(
    elements.dangerousRouteAccess,
    state.credibilityAccess.get(route ? "DANGEROUS_ROUTE_UPDATE" : "DANGEROUS_ROUTE_CREATE"),
  );
  if (elements.dangerousRouteImageNote) {
    elements.dangerousRouteImageNote.textContent = route?.imageUrl
      ? "A photo is already stored. Select a new file only to replace it."
      : "A photo is required. Select a JPG, PNG, or WebP image up to 10 MB.";
  }
  elements.dangerousRouteDialogTitle.textContent = route
    ? state.canManageCheckpoints ? "Edit dangerous route" : "Request dangerous route edit"
    : "New dangerous route";
  elements.dangerousRouteDialog.querySelectorAll("[data-dangerous-route-manager-field]").forEach((field) => { field.hidden = !state.canManageCheckpoints; });
  elements.dangerousRouteDialogLocation.textContent = "Route selected on the map.";
  elements.dangerousRouteDialog.hidden = false;
  form.elements.routeName.focus();
}

function closeDangerousRouteForm(elements, state) {
  elements.dangerousRouteDialog.hidden = true;
  elements.dangerousRouteForm.reset();
  elements.dangerousRouteFormStatus.textContent = "";
  if (elements.dangerousRouteAccess) elements.dangerousRouteAccess.hidden = true;
  cancelDangerousRoutePicking(elements, state);
}

async function deleteDangerousRoute(elements, state, route) {
  if (!state.canManageCheckpoints
      && !ensureFeatureAccess(state, "DANGEROUS_ROUTE_DELETE", "delete dangerous routes")) {
    return;
  }
  const access = state.credibilityAccess.get("DANGEROUS_ROUTE_DELETE");
  const directPrivateDelete = route.visibility === "private" && access?.requiresReview !== true;
  if (!await confirmAction({
    title: state.canManageCheckpoints || directPrivateDelete ? "Delete this dangerous route?" : "Request route deletion?",
    message: route.routeName,
    detail: state.canManageCheckpoints || directPrivateDelete ? "The route warning will be removed from the map. This action cannot be undone." : "A moderator will review this deletion request before the route is removed.",
    confirmLabel: state.canManageCheckpoints || directPrivateDelete ? "Delete route" : "Send request",
    tone: state.canManageCheckpoints || directPrivateDelete ? "danger" : "warning",
  })) return;
  try {
    await mapService.deleteDangerousRoute(route.routeId);
    if (!state.canManageCheckpoints) await loadCredibilityAccess(state);
    if (state.canManageCheckpoints) {
      state.dangerousRoutes = state.dangerousRoutes.filter((item) => item.routeId !== route.routeId);
      showToast({
        title: "Dangerous route deleted",
        message: "The route warning has been removed from the map.",
      });
    }
    else {
      const publicRoutes = await mapService.loadDangerousRoutes();
      state.dangerousRoutes = mergeDangerousRoutes(publicRoutes, await mapService.loadOwnedDangerousRoutes());
      await showNotice({
        title: directPrivateDelete ? "Dangerous route deleted" : "Request submitted",
        message: directPrivateDelete
          ? "Your private dangerous route was deleted."
          : "Your dangerous route deletion was sent for moderator approval.",
        tone: "success",
      });
    }
    closeDetailPanel(elements, state); renderDangerousRoutes(elements, state);
  } catch (error) {
    await showNotice({
      title: "Route not deleted",
      message: credibilityAccessErrorMessage(error) || error.message || "Unable to delete dangerous route.",
      tone: "danger",
    });
  }
}

function mergeDangerousRoutes(publicRoutes, ownedRoutes) {
  const now = Date.now();
  const isActive = (item) => item.status !== "archived"
    && (!item.expiresAt || Date.parse(item.expiresAt) > now);
  const routes = new Map(publicRoutes.filter(isActive).map((item) => [item.routeId, item]));
  ownedRoutes.filter(isActive).forEach((item) => routes.set(item.routeId, item));
  return [...routes.values()];
}

function setDangerousRouteFormDisabled(elements, disabled) {
  elements.dangerousRouteForm.querySelectorAll("input, textarea, select, button").forEach((control) => { control.disabled = disabled; });
}

function renderCheckpointManagement(elements, state) {
  if (!elements.checkpointList) return;
  const fragment = document.createDocumentFragment();
  if (!state.checkpoints.length) {
    const empty = document.createElement("p");
    empty.textContent = "No checkpoints found.";
    fragment.append(empty);
  }
  state.checkpoints.forEach((checkpoint) => {
    const row = document.createElement("article");
    row.className = "checkpoint-list__item";
    const content = document.createElement("div");
    const title = document.createElement("strong");
    title.textContent = checkpoint.checkpointName;
    const meta = document.createElement("span");
    meta.textContent = `${checkpoint.status} · ${checkpoint.riskLevel} risk`;
    content.append(title, meta);
    const actions = document.createElement("div");
    const edit = document.createElement("button");
    edit.type = "button";
    edit.className = "map-button map-button--secondary";
    edit.textContent = "Edit";
    edit.addEventListener("click", () => openCheckpointForm(elements, state, checkpoint));
    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "map-button map-button--danger";
    remove.textContent = "Delete";
    remove.addEventListener("click", () => deleteCheckpoint(elements, state, checkpoint));
    actions.append(edit, remove);
    row.append(content, actions);
    fragment.append(row);
  });
  elements.checkpointList.replaceChildren(fragment);
}

function beginCheckpointPicking(elements, state) {
  if (!state.canManageCheckpoints) return;
  state.directionsPlanner?.close();
  closeCheckpointForm(elements, state);
  cancelDangerousRoutePicking(elements, state);
  if (state.isPickingDangerZone) cancelDangerZonePicking(elements, state);
  closeDetailPanel(elements, state);
  state.isPickingCheckpointLocation = true;
  elements.pickCheckpointHint.hidden = false;
  elements.createOptions.hidden = true;
  elements.pickCheckpointButton.classList.add("is-active");
  elements.pickCheckpointButton.setAttribute("aria-pressed", "true");
  state.map.getCanvas().classList.add("is-picking-checkpoint");
  elements.canvas.focus({ preventScroll: true });
}

function cancelCheckpointPicking(elements, state) {
  state.isPickingCheckpointLocation = false;
  elements.pickCheckpointHint.hidden = true;
  elements.pickCheckpointButton.classList.remove("is-active");
  elements.pickCheckpointButton.setAttribute("aria-pressed", "false");
  state.map.getCanvas().classList.remove("is-picking-checkpoint");
  state.draftCheckpointMarker?.remove();
  state.draftCheckpointMarker = null;
}

function finishCheckpointPicking(elements, state, latitude, longitude) {
  state.isPickingCheckpointLocation = false;
  elements.pickCheckpointHint.hidden = true;
  elements.pickCheckpointButton.classList.remove("is-active");
  elements.pickCheckpointButton.setAttribute("aria-pressed", "false");
  state.map.getCanvas().classList.remove("is-picking-checkpoint");

  state.draftCheckpointMarker?.remove();
  const markerElement = document.createElement("div");
  markerElement.className = "checkpoint-draft-marker";
  markerElement.setAttribute("aria-hidden", "true");
  state.draftCheckpointMarker = new window.mapboxgl.Marker({
    element: markerElement,
    anchor: "bottom",
  })
    .setLngLat([longitude, latitude])
    .addTo(state.map);

  openCheckpointForm(elements, state, null, { latitude, longitude });
}

function openCheckpointForm(elements, state, checkpoint = null, coordinates = null) {
  if (!state.canManageCheckpoints
      && !ensureFeatureAccess(state, checkpoint ? "CHECKPOINT_UPDATE" : "CHECKPOINT_CREATE", checkpoint ? "update checkpoints" : "create checkpoints")) {
    return;
  }
  const form = elements.checkpointForm;
  const sequence = ++state.checkpointFormSequence;
  form.reset();
  clearCheckpointImagePreview(elements, state);
  elements.checkpointFormStatus.textContent = "";
  form.elements.checkpointId.value = checkpoint?.checkpointId || "";
  form.elements.checkpointName.value = checkpoint?.checkpointName || "";
  form.elements.description.value = checkpoint?.description || "";
  form.elements.latitude.value = checkpoint?.latitude ?? coordinates?.latitude ?? "";
  form.elements.longitude.value = checkpoint?.longitude ?? coordinates?.longitude ?? "";
  form.elements.riskLevel.value = checkpoint?.riskLevel || "unknown";
  form.elements.status.value = checkpoint?.status || "pending";
  form.elements.visibility.value = checkpoint?.visibility || "public";
  elements.checkpointImageInput.required = state.canManageCheckpoints && !checkpoint;
  form.elements.expiresAt.min = expirationInputValue(new Date(Date.now() + 60_000));
  form.elements.expiresAt.value = expirationInputValue(checkpoint?.expiresAt);
  renderFeatureAccessNotice(
    elements.checkpointAccess,
    state.credibilityAccess.get(checkpoint ? "CHECKPOINT_UPDATE" : "CHECKPOINT_CREATE"),
  );
  const isUserRequest = checkpoint && !state.canManageCheckpoints;
  elements.checkpointDialogTitle.textContent = isUserRequest
    ? "Request checkpoint edit"
    : checkpoint ? "Edit checkpoint" : "New checkpoint";
  elements.checkpointDialog.querySelectorAll("[data-checkpoint-manager-field]").forEach((field) => {
    field.hidden = Boolean(isUserRequest);
  });
  const latitude = Number(form.elements.latitude.value);
  const longitude = Number(form.elements.longitude.value);
  elements.checkpointDialogLocation.textContent = isUserRequest
    ? "The checkpoint location, risk level, and photo will remain unchanged."
    : isCoordinate(latitude, longitude)
    ? "Location selected on the map."
    : "Select a checkpoint location on the map.";
  elements.checkpointDialog.hidden = false;
  if (checkpoint?.imageUrl && !isUserRequest) {
    elements.checkpointImagePreview.hidden = false;
    elements.checkpointImageName.textContent = "Current checkpoint photo";
    elements.checkpointImageNote.textContent = "Choose a new file only if you want to replace it.";
    mapService.loadCheckpointImage(checkpoint.checkpointId)
      .then((blob) => {
        if (sequence !== state.checkpointFormSequence || elements.checkpointDialog.hidden) return;
        setCheckpointPreviewSource(elements, state, blob);
      })
      .catch(() => {
        if (sequence === state.checkpointFormSequence) {
          elements.checkpointImagePreview.hidden = true;
        }
      });
  }
  window.requestAnimationFrame(() => form.elements.checkpointName.focus());
}

function closeCheckpointForm(elements, state) {
  state.checkpointFormSequence++;
  elements.checkpointDialog.hidden = true;
  elements.checkpointForm.reset();
  elements.checkpointFormStatus.textContent = "";
  if (elements.checkpointAccess) elements.checkpointAccess.hidden = true;
  clearCheckpointImagePreview(elements, state);
  cancelCheckpointPicking(elements, state);
}

function validateCheckpointImage(file) {
  if (!file.type.startsWith("image/")) return "Please select a valid image file.";
  if (file.size <= 0 || file.size > MAX_CHECKPOINT_IMAGE_BYTES) {
    return "Checkpoint photos must be no larger than 10 MB.";
  }
  return "";
}

function showCheckpointImagePreview(elements, state, file, name, note) {
  setCheckpointPreviewSource(elements, state, file);
  elements.checkpointImageName.textContent = name;
  elements.checkpointImageNote.textContent = note;
  elements.checkpointImagePreview.hidden = false;
}

function setCheckpointPreviewSource(elements, state, blob) {
  if (state.checkpointPreviewUrl) URL.revokeObjectURL(state.checkpointPreviewUrl);
  state.checkpointPreviewUrl = URL.createObjectURL(blob);
  elements.checkpointImagePreviewImage.src = state.checkpointPreviewUrl;
}

function clearCheckpointImagePreview(elements, state) {
  if (state.checkpointPreviewUrl) URL.revokeObjectURL(state.checkpointPreviewUrl);
  state.checkpointPreviewUrl = null;
  elements.checkpointImagePreviewImage.removeAttribute("src");
  elements.checkpointImageName.textContent = "";
  elements.checkpointImageNote.textContent = "";
  elements.checkpointImagePreview.hidden = true;
}

async function deleteCheckpoint(elements, state, checkpoint) {
  if (!state.canManageCheckpoints
      && !ensureFeatureAccess(state, "CHECKPOINT_DELETE", "delete checkpoints")) {
    return;
  }
  const access = state.credibilityAccess.get("CHECKPOINT_DELETE");
  const directPrivateDelete = checkpoint.visibility === "private" && access?.requiresReview !== true;
  if (!await confirmAction({
    title: state.canManageCheckpoints || directPrivateDelete ? "Delete this checkpoint?" : "Request checkpoint deletion?",
    message: checkpoint.checkpointName,
    detail: state.canManageCheckpoints || directPrivateDelete ? "The checkpoint will be removed from the map. This action cannot be undone." : "A moderator will review this deletion request before the checkpoint is removed.",
    confirmLabel: state.canManageCheckpoints || directPrivateDelete ? "Delete checkpoint" : "Send request",
    tone: state.canManageCheckpoints || directPrivateDelete ? "danger" : "warning",
  })) return;
  try {
    await mapService.deleteCheckpoint(checkpoint.checkpointId);
    if (!state.canManageCheckpoints) await loadCredibilityAccess(state);
    if (state.canManageCheckpoints) {
      state.checkpoints = state.checkpoints.filter(
        (item) => item.checkpointId !== checkpoint.checkpointId,
      );
      renderCheckpointManagement(elements, state);
    } else {
      await loadLatestCheckpoints(elements, state);
    }
    closeDetailPanel(elements, state);
    renderCheckpointMarkers(elements, state, state.checkpoints);
    if (state.canManageCheckpoints) {
      if (elements.checkpointStatus) elements.checkpointStatus.textContent = "Checkpoint deleted.";
      showToast({
        title: "Checkpoint deleted",
        message: "The checkpoint has been removed from the community map.",
      });
    } else {
      await showNotice({
        title: directPrivateDelete ? "Checkpoint deleted" : "Request submitted",
        message: directPrivateDelete
          ? "Your private checkpoint was deleted."
          : "Your checkpoint deletion was sent for moderator approval.",
        tone: "success",
      });
    }
  } catch (error) {
    if (!state.canManageCheckpoints) {
      await showNotice({
        title: "Request not sent",
        message: credibilityAccessErrorMessage(error)
          || error.message
          || `Unable to request checkpoint deletion (HTTP ${error.status || "error"}).`,
        tone: "danger",
      });
    } else if (elements.checkpointStatus) {
      elements.checkpointStatus.textContent = `Unable to delete checkpoint (HTTP ${error.status || "error"}).`;
    }
  }
}

async function loadCredibilityAccess(state) {
  try {
    const status = await credibilityService.getAccess();
    state.credibilityScore = Number(status?.score);
    state.credibilityAccess = new Map(
      (status?.features || []).map((item) => [item.featureCode, item]),
    );
    state.credibilityAccessLoaded = true;
    state.credibilityAccessError = null;
  } catch (error) {
    state.credibilityAccessLoaded = false;
    state.credibilityAccessError = error;
  }
}

export function ensureFeatureAccess(state, featureCode, action) {
  // Map moderators are authorized by the map-management endpoints and do not
  // have a customer credibility profile to load.
  if (state.canManageCheckpoints) return true;

  const decision = state.credibilityAccess?.get(featureCode);
  if (!state.credibilityAccessLoaded || !decision) {
    window.alert(`Unable to verify whether you can ${action}. Check your connection and try again.`);
    return false;
  }
  if (decision.isAllowed !== false) return true;
  const required = Number(decision.requiredScore);
  const current = Number(state.credibilityScore);
  const requiredText = Number.isFinite(required) && required > 0
    ? ` This action requires at least ${required} credibility points.`
    : "";
  const currentText = Number.isFinite(current) ? ` Current score: ${current}.` : "";
  window.alert(`You cannot ${action} at your current credibility level.${requiredText}${currentText}`);
  return false;
}

function renderFeatureAccessNotice(element, decision) {
  if (!element) return;
  const parts = [];
  if (decision?.requiresReview) parts.push("Moderator review is required before this change takes effect.");
  if (Number.isFinite(Number(decision?.maxUsage))) {
    const remaining = Number(decision.remainingUsage);
    const maximum = Number(decision.maxUsage);
    parts.push(`${Number.isFinite(remaining) ? remaining : 0} of ${maximum} submissions remain in this quota window.`);
  }
  if (decision?.resetAt) parts.push(`Quota resets ${new Date(decision.resetAt).toLocaleString()}.`);
  element.textContent = parts.join(" ");
  element.hidden = parts.length === 0;
}

function commentAccessOptions(state) {
  return {
    accessDecision: state.credibilityAccessLoaded
      ? state.credibilityAccess?.get("COMMENT_CREATE") ?? null
      : { isAllowed: false, message: "Unable to verify comment access. Check your connection and try again." },
    currentScore: state.credibilityScore,
    onUsageRecorded: async () => {
      await loadCredibilityAccess(state);
      return state.credibilityAccess.get("COMMENT_CREATE") ?? null;
    },
  };
}

function mergeCheckpoints(publicCheckpoints, ownedCheckpoints) {
  const now = Date.now();
  const isActive = (item) => item.status !== "archived"
    && (!item.expiresAt || Date.parse(item.expiresAt) > now);
  const checkpoints = new Map(publicCheckpoints.filter(isActive).map((item) => [item.checkpointId, item]));
  ownedCheckpoints.filter(isActive).forEach((item) => checkpoints.set(item.checkpointId, item));
  return [...checkpoints.values()];
}

function setCheckpointFormDisabled(elements, disabled) {
  elements.checkpointForm.querySelectorAll("input, textarea, select, button").forEach((control) => {
    control.disabled = disabled;
  });
}

function loadMapboxSdk(version) {
  if (window.mapboxgl?.Map) return Promise.resolve();

  const sdkVersion = /^[0-9.]+$/.test(version ?? "") ? version : DEFAULT_SDK_VERSION;
  const baseUrl = `https://api.mapbox.com/mapbox-gl-js/v${sdkVersion}`;
  loadMapboxStyles(`${baseUrl}/mapbox-gl.css`);

  return new Promise((resolve, reject) => {
    const script = document.createElement("script");
    let timeoutId;
    const cleanup = () => {
      window.clearTimeout(timeoutId);
      script.onload = null;
      script.onerror = null;
    };

    script.async = true;
    script.src = `${baseUrl}/mapbox-gl.js`;
    script.onload = () => {
      cleanup();
      if (window.mapboxgl?.Map) resolve();
      else reject(new Error("The Mapbox SDK loaded but did not initialize."));
    };
    script.onerror = () => {
      cleanup();
      script.remove();
      reject(new Error("The Mapbox SDK could not be loaded. Check the network connection."));
    };
    timeoutId = window.setTimeout(() => {
      cleanup();
      script.remove();
      reject(new Error("The Mapbox SDK did not become ready within 15 seconds."));
    }, 15000);
    document.head.append(script);
  });
}

function loadMapboxStyles(url) {
  if (document.querySelector("link[data-mapbox-styles]")) return;

  const stylesheet = document.createElement("link");
  stylesheet.rel = "stylesheet";
  stylesheet.href = url;
  stylesheet.dataset.mapboxStyles = "true";
  document.head.append(stylesheet);
}

function createMap(canvas, configuration, onGeolocate) {
  window.mapboxgl.accessToken = configuration.apiKey;
  const map = new window.mapboxgl.Map({
    container: canvas,
    style: configuration.styleUrl,
    center: DEFAULT_CENTER,
    zoom: DEFAULT_ZOOM,
    language: MAP_LANGUAGE,
    worldview: MAP_WORLDVIEW,
  });
  map.addControl(new window.mapboxgl.NavigationControl(), "top-right");
  const geolocate = new window.mapboxgl.GeolocateControl({
    // A cached/network position is usually available immediately and is accurate enough
    // to center the map. Requiring GPS here can leave desktop browsers waiting indefinitely.
    positionOptions: {
      enableHighAccuracy: false,
      timeout: LOCATION_REQUEST_TIMEOUT_MS,
      maximumAge: LOCATION_CACHE_MAX_AGE_MS,
    },
    trackUserLocation: true,
    showUserHeading: true,
    showAccuracyCircle: true,
  });
  geolocate.on("geolocate", onGeolocate);
  geolocate.on("error", () => onGeolocate(null));
  map.addControl(geolocate, "top-right");
  return { map, geolocate };
}

function ensureMapboxSupport() {
  if (typeof window.mapboxgl?.supported === "function" && !window.mapboxgl.supported()) {
    throw new Error(WEBGL_UNAVAILABLE_MESSAGE);
  }
}

function normalizeMapInitializationError(error) {
  const message = String(error?.message ?? error ?? "");
  if (/web\s*gl|graphics context/i.test(message)) {
    return new Error(WEBGL_UNAVAILABLE_MESSAGE);
  }
  return error instanceof Error && error.message
    ? error
    : new Error("Unable to initialize Mapbox.");
}

function applyVietnamLocalization(map) {
  map.setLanguage(MAP_LANGUAGE);
  map.setWorldview(MAP_WORLDVIEW);
}

function addVietnamMaritimeLabels(map) {
  if (!map.getSource(VIETNAM_MARITIME_LABELS_SOURCE)) {
    map.addSource(VIETNAM_MARITIME_LABELS_SOURCE, {
      type: "geojson",
      data: VIETNAM_MARITIME_LABELS,
    });
  }

  if (!map.getLayer(EAST_SEA_LABEL_LAYER)) {
    map.addLayer({
      id: EAST_SEA_LABEL_LAYER,
      type: "symbol",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 3,
      maxzoom: 9,
      filter: ["==", ["get", "kind"], "sea"],
      layout: {
        "text-field": ["get", "label"],
        "text-font": ["Open Sans Italic", "Arial Unicode MS Regular"],
        "text-size": ["interpolate", ["linear"], ["zoom"], 3, 14, 7, 22],
        "text-letter-spacing": 0.15,
        "text-allow-overlap": true,
        "text-ignore-placement": true,
      },
      paint: {
        "text-color": "#356b8c",
        "text-halo-color": "rgba(255, 255, 255, 0.9)",
        "text-halo-width": 1.5,
      },
    });
  }

  if (!map.getLayer(VIETNAM_ARCHIPELAGO_LABELS_LAYER)) {
    map.addLayer({
      id: VIETNAM_ARCHIPELAGO_LABELS_LAYER,
      type: "symbol",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 3,
      maxzoom: 8,
      filter: ["==", ["get", "kind"], "archipelago"],
      layout: {
        "text-field": ["get", "label"],
        "text-font": ["Open Sans Semibold", "Arial Unicode MS Bold"],
        "text-size": ["interpolate", ["linear"], ["zoom"], 3, 11, 7, 16],
        "text-max-width": 14,
        "text-allow-overlap": true,
        "text-ignore-placement": true,
      },
      paint: {
        "text-color": "#8a2d1d",
        "text-halo-color": "rgba(255, 255, 255, 0.95)",
        "text-halo-width": 1.5,
      },
    });
  }

  if (!map.getLayer(VIETNAM_ISLAND_POINTS_LAYER)) {
    map.addLayer({
      id: VIETNAM_ISLAND_POINTS_LAYER,
      type: "circle",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 6,
      filter: ["==", ["get", "kind"], "island"],
      paint: {
        "circle-radius": ["interpolate", ["linear"], ["zoom"], 6, 3, 12, 7, 18, 10],
        "circle-color": "#d63c2f",
        "circle-stroke-color": "#ffffff",
        "circle-stroke-width": 2,
      },
    });
  }

  if (!map.getLayer(VIETNAM_ISLAND_LABELS_LAYER)) {
    map.addLayer({
      id: VIETNAM_ISLAND_LABELS_LAYER,
      type: "symbol",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 6,
      filter: ["==", ["get", "kind"], "island"],
      layout: {
        "text-field": ["get", "label"],
        "text-font": ["Open Sans Semibold", "Arial Unicode MS Bold"],
        "text-size": ["interpolate", ["linear"], ["zoom"], 6, 11, 12, 15],
        "text-anchor": "left",
        "text-offset": [0.8, 0],
        "text-max-width": 12,
        "text-allow-overlap": true,
        "text-ignore-placement": true,
      },
      paint: {
        "text-color": "#641d14",
        "text-halo-color": "rgba(255, 255, 255, 0.98)",
        "text-halo-width": 2,
      },
    });
  }
}

function waitForMapLoad(map) {
  if (map.loaded()) return Promise.resolve();

  return new Promise((resolve, reject) => {
    let lastError = null;
    const cleanup = () => {
      window.clearTimeout(timeoutId);
      map.off("load", onLoad);
      map.off("error", onError);
    };
    const onLoad = () => {
      cleanup();
      resolve();
    };
    const onError = (event) => {
      lastError = event?.error || null;
      console.warn("Mapbox resource failed while loading.", lastError);
    };
    const timeoutId = window.setTimeout(() => {
      cleanup();
      const message = String(lastError?.message ?? lastError ?? "");
      reject(
        message.toLowerCase().includes("failed to fetch")
          ? new Error(
              "Mapbox could not load map resources. Check the public token and its URL restrictions.",
            )
          : lastError ||
              new Error(
                "The Mapbox base map did not load within 20 seconds. Check the token and allowed URLs.",
              ),
      );
    }, 20000);
    map.on("load", onLoad);
    map.on("error", onError);
  });
}

function bindSearch(elements, state) {
  elements.searchForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const query = elements.searchInput.value.trim();
    if (query.length < 2) {
      elements.searchStatus.textContent = "Enter at least 2 characters to search.";
      elements.searchInput.focus();
      return;
    }

    setSearchLoading(elements, true);
    elements.searchStatus.textContent = "Searching addresses and places...";
    elements.searchResults.hidden = true;

    try {
      const results = await mapService.searchPlaces(query);
      renderSearchResults(elements, state, results);
      elements.searchStatus.textContent = results.length
        ? `${results.length} place${results.length === 1 ? "" : "s"} found.`
        : "No places matched your search.";
      elements.clearSearchButton.hidden = false;
    } catch (error) {
      console.error("Place search failed.", error);
      elements.searchStatus.textContent =
        "Location search failed. Check the network and Mapbox AccessToken, then try again.";
    } finally {
      setSearchLoading(elements, false);
    }
  });

  elements.clearSearchButton.addEventListener("click", () => clearSelection(elements, state));
}

function renderSearchResults(elements, state, results) {
  const fragment = document.createDocumentFragment();
  results.forEach((place) => {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "map-search-result";

    const title = document.createElement("strong");
    title.textContent = place.name || place.display;
    const address = document.createElement("span");
    address.textContent = place.address || place.display;

    button.append(title, address);
    button.addEventListener("click", () => selectPlace(elements, state, place));
    fragment.append(button);
  });
  elements.searchResults.replaceChildren(fragment);
  elements.searchResults.hidden = results.length === 0;
}

async function selectPlace(elements, state, place) {
  state.selectedRefId = place.refId;
  elements.searchStatus.textContent = "Loading location details...";

  try {
    const detail = await mapService.loadPlaceDetail(place.refId);
    if (state.selectedRefId !== place.refId) return;
    if (!isCoordinate(detail.latitude, detail.longitude)) {
      throw new Error("Mapbox returned invalid coordinates for this place.");
    }

    showPlaceOnMap(elements, state, detail, place);
    elements.searchResults.hidden = true;
    elements.searchStatus.textContent = "Location selected.";
  } catch (error) {
    console.error("Place detail failed.", error);
    if (state.selectedRefId === place.refId) {
      elements.searchStatus.textContent = "Unable to load this location's details.";
    }
  }
}

function showPlaceOnMap(elements, state, detail, suggestion) {
  state.selectedMarker?.remove();
  const coordinate = [Number(detail.longitude), Number(detail.latitude)];
  const marker = new window.mapboxgl.Marker({ color: "#dc2626" })
    .setLngLat(coordinate)
    .addTo(state.map);
  state.selectedMarker = marker;
  state.activeCheckpointElement?.classList.remove("is-active");
  state.activeCheckpointElement = null;
  const content = createLocationDetail(detail, suggestion);
  const directionsButton = document.createElement("button");
  directionsButton.type = "button";
  directionsButton.className = "map-button";
  directionsButton.textContent = "Directions to this point";
  directionsButton.addEventListener("click", () => {
    closeDetailPanel(elements, state);
    state.selectedMarker?.remove();
    state.selectedMarker = null;
    state.directionsPlanner.setDestination(
      { latitude: Number(detail.latitude), longitude: Number(detail.longitude) },
      detail.name || suggestion.name || "Selected location",
    );
  });
  content.append(directionsButton);
  openDetailPanel(elements, content, state);
  state.map.flyTo({
    center: coordinate,
    zoom: LOCATION_ZOOM,
    essential: true,
    padding: detailPanelPadding(),
  });
}

function createLocationDetail(detail, suggestion) {
  const article = document.createElement("article");
  article.className = "map-detail-card";

  const eyebrow = document.createElement("p");
  eyebrow.className = "map-detail-card__eyebrow";
  eyebrow.textContent = "Selected place";

  const title = document.createElement("h2");
  title.className = "map-detail-card__title";
  title.textContent = detail.name || suggestion.name || "Selected location";

  const address = document.createElement("p");
  address.className = "map-detail-card__address";
  address.textContent = detail.display || detail.address || suggestion.display || "";

  const details = document.createElement("dl");
  details.className = "map-detail-card__details";
  const rows = [
    ["Street", detail.street],
    ["Ward", detail.ward],
    ["District", detail.district],
    ["City / Province", detail.city],
    [
      "Coordinates",
      `${Number(detail.latitude).toFixed(6)}, ${Number(detail.longitude).toFixed(6)}`,
    ],
  ];
  rows
    .filter(([, value]) => String(value ?? "").trim())
    .forEach(([labelText, valueText]) => {
      appendDetailRow(details, labelText, valueText);
    });

  article.append(eyebrow, title);
  if (address.textContent) article.append(address);
  article.append(details);
  return article;
}

function openDetailPanel(elements, content, state) {
  state?.directionsPlanner?.close();
  elements.detailContent.replaceChildren(content);
  elements.detailPanel.inert = false;
  elements.detailPanel.classList.add("is-open");
  elements.detailPanel.closest(".map-page")?.classList.add("is-detail-open");
  elements.detailPanel.setAttribute("aria-hidden", "false");
}

function closeDetailPanel(elements, state) {
  elements.detailPanel.classList.remove("is-open");
  elements.detailPanel.closest(".map-page")?.classList.remove("is-detail-open");
  elements.detailPanel.setAttribute("aria-hidden", "true");
  elements.detailPanel.inert = true;
  state.activeCheckpointElement?.classList.remove("is-active");
  state.activeCheckpointElement = null;
}

function detailPanelPadding() {
  return window.matchMedia("(max-width: 40rem)").matches
    ? { top: 40, right: 20, bottom: 300, left: 20 }
    : { top: 40, right: 40, bottom: 40, left: 420 };
}

function clearSelection(elements, state) {
  state.directionsPlanner?.close();
  elements.searchInput.value = "";
  elements.searchStatus.textContent = "";
  elements.searchResults.replaceChildren();
  elements.searchResults.hidden = true;
  elements.clearSearchButton.hidden = true;
  state.selectedRefId = null;
  state.selectedMarker?.remove();
  state.selectedMarker = null;
  closeDetailPanel(elements, state);
  state.map.flyTo({ center: DEFAULT_CENTER, zoom: DEFAULT_ZOOM });
  elements.searchInput.focus();
}

function setLoading(elements, isLoading) {
  elements.loading.hidden = !isLoading;
}

function setSearchLoading(elements, isLoading) {
  elements.searchInput.disabled = isLoading;
  elements.searchButton.disabled = isLoading;
}

function showMapError(elements, message) {
  elements.error.textContent = message;
  elements.error.hidden = false;
  elements.retryButton.hidden = false;
}

function isCoordinate(latitude, longitude) {
  const lat = Number(latitude);
  const lng = Number(longitude);
  return Number.isFinite(lat) && Number.isFinite(lng) && lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180;
}
