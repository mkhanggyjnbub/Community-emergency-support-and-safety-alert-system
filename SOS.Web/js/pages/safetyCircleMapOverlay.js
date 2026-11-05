import { safetyCircleService } from "../services/safetyCircleService.js";
import { mapService } from "../services/mapService.js?v=20261104.3";
import { getVisibleSafetyCircleIds } from "../utils/safetyCircleMapPreferences.js";
import {
  formatLiveLocationAge,
  isLocationLive,
} from "../utils/liveLocationPresentation.js?v=20261104.2";

const keyFor = (state) => `${state.circleId}:${state.userId}`;
const initialsFor = (name) => String(name || "?").trim().split(/\s+/)
  .filter(Boolean).slice(0, 2).map((part) => part[0].toUpperCase()).join("") || "?";
const coordinateKey = (location) =>
  `${Number(location.latitude).toFixed(6)},${Number(location.longitude).toFixed(6)}`;
const coordinateFallback = (location) =>
  `${Number(location.latitude).toFixed(6)}, ${Number(location.longitude).toFixed(6)}`;
const normalizedName = (name) => String(name || "").trim().toLocaleLowerCase("vi");

function renderAvatar(container, location) {
  const name = location.displayName || "Circle member";
  const renderFallback = () => {
    container.replaceChildren();
    container.textContent = initialsFor(name);
  };
  const avatarUrl = String(location.avatarUrl || "").trim();
  if (!avatarUrl) {
    renderFallback();
    return;
  }

  let parsedUrl;
  try { parsedUrl = new URL(avatarUrl); } catch { renderFallback(); return; }
  if (!["http:", "https:"].includes(parsedUrl.protocol)) {
    renderFallback();
    return;
  }

  const currentImage = container.querySelector(":scope > img");
  if (currentImage?.src === parsedUrl.href) {
    currentImage.alt = name;
    return;
  }

  const image = document.createElement("img");
  image.alt = name;
  image.decoding = "async";
  image.addEventListener("error", () => {
    if (container.firstElementChild === image) renderFallback();
  }, { once: true });
  image.src = parsedUrl.href;
  container.replaceChildren(image);
}

function popupFor(location) {
  const panel = document.createElement("article");
  panel.className = "map-circle-popup";

  const header = document.createElement("header");
  header.className = "map-circle-popup__header";
  const avatar = document.createElement("span");
  avatar.className = "map-circle-popup__avatar";
  avatar.dataset.popupAvatar = "";
  const identity = document.createElement("div");
  const name = document.createElement("strong");
  name.dataset.popupName = "";
  const state = document.createElement("span");
  state.className = "map-circle-popup__status";
  state.dataset.popupStatus = "";
  identity.append(name, state);
  header.append(avatar, identity);

  const details = document.createElement("dl");
  details.className = "map-circle-popup__details";
  for (const [label, dataName] of [["Last Updated", "popupUpdated"], ["Address", "popupAddress"]]) {
    const row = document.createElement("div");
    const term = document.createElement("dt");
    term.textContent = label;
    const value = document.createElement("dd");
    value.dataset[dataName] = "";
    row.append(term, value);
    details.append(row);
  }

  const warning = document.createElement("p");
  warning.className = "map-circle-popup__warning";
  warning.dataset.popupWarning = "";
  warning.textContent = "The last known location may no longer be accurate.";
  panel.append(header, details, warning);
  return panel;
}

function updatePopup(panel, location, realtimeConnected, address, circleLabel) {
  const live = isLocationLive(location, realtimeConnected);
  const displayName = location.displayName || "Circle member";
  panel.querySelector("[data-popup-name]").textContent = displayName;
  const status = panel.querySelector("[data-popup-status]");
  status.textContent = circleLabel || "Safety Circle";
  const locationState = live ? "Live location" : "Last known location";
  status.title = `${status.textContent} — ${locationState}`;
  status.setAttribute("aria-label", `${status.textContent}, ${locationState}`);
  status.classList.toggle("map-circle-popup__status--live", live);
  panel.querySelector("[data-popup-updated]").textContent = formatLiveLocationAge(location.capturedAt);
  panel.querySelector("[data-popup-address]").textContent = address || coordinateFallback(location);
  panel.querySelector("[data-popup-warning]").hidden = live;
  renderAvatar(panel.querySelector("[data-popup-avatar]"), location);
}

export function mountSafetyCircleMapOverlay(root, map, userId, mapboxAccessToken) {
  const status = root.querySelector("[data-circle-overlay-status]");
  const indicators = root.querySelector("[data-circle-indicators]");
  const markers = new Map();
  const circleMetadata = new Map();
  let visibleCircleIds = getVisibleSafetyCircleIds(userId);
  let requestSequence = 0;
  let pendingEvents = null;
  let circleMetadataRequest = null;
  let realtimeConnected = document.documentElement.dataset.sosRealtimeState !== "disconnected";

  function circleLabelFor(location) {
    const metadata = circleMetadata.get(String(location.circleId));
    if (!metadata) return "Safety Circle";
    const ownerLocation = String(metadata.ownerUserId || "") === String(location.userId)
      || (normalizedName(metadata.ownerName)
        && normalizedName(metadata.ownerName) === normalizedName(location.displayName));
    return ownerLocation ? "Owner Circle" : `${metadata.ownerName || metadata.circleName}'s Circle`;
  }

  function loadCircleMetadata() {
    if (circleMetadataRequest) return circleMetadataRequest;
    circleMetadataRequest = Promise.allSettled([
      safetyCircleService.getOverview(),
      safetyCircleService.getMemberships(),
    ]).then(([overviewResult, membershipsResult]) => {
      circleMetadata.clear();
      if (overviewResult.status === "fulfilled") {
        const overview = overviewResult.value;
        circleMetadata.set(String(overview.circleId), {
          circleName: overview.circleName,
          ownerName: overview.owner.fullName,
          ownerUserId: overview.owner.userId,
        });
      }
      if (membershipsResult.status === "fulfilled") {
        for (const membership of membershipsResult.value) {
          if (membership.status !== "accepted") continue;
          circleMetadata.set(String(membership.circleId), {
            circleName: membership.circleName,
            ownerName: membership.ownerName,
            ownerUserId: null,
          });
        }
      }
      refreshMarkers();
    }).finally(() => { circleMetadataRequest = null; });
    return circleMetadataRequest;
  }

  function cancelAddressLookup(item) {
    if (item.geocodeTimer) window.clearTimeout(item.geocodeTimer);
    item.geocodeTimer = null;
    item.geocodeAbort?.abort();
    item.geocodeAbort = null;
    item.geocodeSequence += 1;
  }

  function resolveAddress(item) {
    const coordinates = coordinateKey(item.location);
    if (coordinates === item.addressCoordinateKey) return;
    cancelAddressLookup(item);
    item.addressCoordinateKey = coordinates;
    item.address = null;
    const sequence = ++item.geocodeSequence;
    const location = item.location;
    item.geocodeTimer = window.setTimeout(async () => {
      item.geocodeTimer = null;
      const controller = new AbortController();
      item.geocodeAbort = controller;
      try {
        const address = await mapService.reverseGeocode(
          location.latitude,
          location.longitude,
          mapboxAccessToken,
          controller.signal,
        );
        if (sequence !== item.geocodeSequence
            || coordinateKey(item.location) !== coordinates) return;
        item.address = address;
        updatePopup(
          item.popupElement,
          item.location,
          realtimeConnected,
          item.address,
          circleLabelFor(item.location),
        );
      } catch (error) {
        if (error?.name !== "AbortError"
            && sequence === item.geocodeSequence
            && coordinateKey(item.location) === coordinates) {
          item.address = null;
        }
      } finally {
        if (sequence === item.geocodeSequence) item.geocodeAbort = null;
      }
    }, 250);
  }

  function clear() {
    for (const item of markers.values()) {
      if (item.freshTimer) window.clearTimeout(item.freshTimer);
      cancelAddressLookup(item);
      item.marker.remove();
      item.indicator.remove();
    }
    markers.clear();
  }

  function refreshMarkers() {
    const canvas = map.getCanvas();
    const width = canvas.clientWidth;
    const height = canvas.clientHeight;
    for (const item of markers.values()) {
      const location = item.location;
      const live = isLocationLive(location, realtimeConnected);
      item.element.classList.toggle("map-circle-marker--stale", !live);
      item.indicator.classList.toggle("map-circle-indicator--stale", !live);
      updatePopup(
        item.popupElement,
        location,
        realtimeConnected,
        item.address,
        circleLabelFor(location),
      );
      const point = map.project([location.longitude, location.latitude]);
      const offscreen = point.x < 0 || point.x > width || point.y < 0 || point.y > height;
      item.indicator.hidden = !offscreen;
      if (offscreen) {
        item.indicator.style.left = `${Math.max(20, Math.min(width - 20, point.x))}px`;
        item.indicator.style.top = `${Math.max(20, Math.min(height - 20, point.y))}px`;
      }
    }
  }

  function upsert(location) {
    if (!location?.circleId || !location?.userId || !visibleCircleIds.has(String(location.circleId))) return;
    if (location.expiresAt && Date.now() >= Date.parse(location.expiresAt)) return;
    const key = keyFor(location);
    let item = markers.get(key);
    if (item && Date.parse(location.capturedAt) < Date.parse(item.location.capturedAt)) return;
    if (!item) {
      const element = document.createElement("button");
      element.type = "button";
      element.className = "map-circle-marker";
      element.setAttribute("aria-label", `${location.displayName || "Circle member"} location`);
      renderAvatar(element, location);
      const popupElement = popupFor(location);
      const popup = new window.mapboxgl.Popup({ offset: 22, closeButton: true, closeOnClick: true })
        .setMaxWidth("min(22rem, calc(100vw - 2rem))")
        .setDOMContent(popupElement);
      const marker = new window.mapboxgl.Marker({ element })
        .setLngLat([location.longitude, location.latitude]).setPopup(popup).addTo(map);
      const indicator = document.createElement("button");
      indicator.type = "button";
      indicator.className = "map-circle-indicator";
      indicator.title = `Show ${location.displayName || "circle member"} on map`;
      renderAvatar(indicator, location);
      indicator.addEventListener("click", () => {
        map.flyTo({ center: [item.location.longitude, item.location.latitude],
          zoom: Math.max(map.getZoom(), 12), essential: true });
        marker.togglePopup();
      });
      indicators.append(indicator);
      item = {
        marker,
        element,
        indicator,
        popupElement,
        location,
        address: null,
        addressCoordinateKey: null,
        geocodeSequence: 0,
        geocodeTimer: null,
        geocodeAbort: null,
      };
      markers.set(key, item);
    }
    item.location = location;
    item.marker.setLngLat([location.longitude, location.latitude]);
    item.element.setAttribute("aria-label", `${location.displayName || "Circle member"} location`);
    item.indicator.title = `Show ${location.displayName || "circle member"} on map`;
    renderAvatar(item.element, location);
    renderAvatar(item.indicator, location);
    resolveAddress(item);
    if (item.freshTimer) window.clearTimeout(item.freshTimer);
    const freshDelay = Date.parse(location.freshUntil) - Date.now();
    item.freshTimer = freshDelay > 0
      ? window.setTimeout(refreshMarkers, freshDelay + 20) : null;
    refreshMarkers();
  }

  function removeLocation(state) {
    const key = keyFor(state);
    const item = markers.get(key);
    if (!item) return;
    if (item.freshTimer) window.clearTimeout(item.freshTimer);
    cancelAddressLookup(item);
    item.marker.remove();
    item.indicator.remove();
    markers.delete(key);
    refreshMarkers();
  }

  function removeCircle(circleId) {
    for (const [key, item] of markers) {
      if (String(item.location.circleId) !== String(circleId)) continue;
      if (item.freshTimer) window.clearTimeout(item.freshTimer);
      cancelAddressLookup(item);
      item.marker.remove();
      item.indicator.remove();
      markers.delete(key);
    }
    refreshMarkers();
  }

  async function synchronize() {
    const sequence = ++requestSequence;
    if (visibleCircleIds.size === 0) {
      pendingEvents = null;
      clear();
      status.hidden = true;
      return;
    }
    void loadCircleMetadata();
    const queued = [];
    pendingEvents = queued;
    status.hidden = false;
    status.textContent = "Loading circle locations…";
    try {
      const locations = await safetyCircleService.getLiveLocations();
      if (sequence !== requestSequence) return;
      clear();
      const visibleLocations = locations.filter((location) => visibleCircleIds.has(String(location.circleId)));
      for (const location of visibleLocations) upsert(location);
      for (const event of queued) event();
      pendingEvents = null;
      status.textContent = "";
      status.hidden = true;
    } catch {
      if (sequence !== requestSequence) return;
      clear();
      pendingEvents = null;
      status.textContent = "Could not load the selected circle locations.";
    }
  }

  document.addEventListener("sos:circle-map-preference-changed", (event) => {
    if (String(event.detail?.userId) !== String(userId)) return;
    visibleCircleIds = getVisibleSafetyCircleIds(userId);
    void synchronize();
  });
  document.addEventListener("sos:location-updated", (event) => {
    if (!visibleCircleIds.has(String(event.detail?.circleId))) return;
    if (pendingEvents) pendingEvents.push(() => upsert(event.detail));
    else upsert(event.detail);
  });
  document.addEventListener("sos:location-stopped", (event) => {
    if (pendingEvents) pendingEvents.push(() => removeLocation(event.detail));
    else removeLocation(event.detail);
  });
  document.addEventListener("sos:location-access-revoked", (event) => {
    if (pendingEvents) pendingEvents.push(() => removeCircle(event.detail?.circleId));
    else removeCircle(event.detail?.circleId);
  });
  document.addEventListener("sos:realtime-disconnected", () => {
    realtimeConnected = false;
    refreshMarkers();
  });
  document.addEventListener("sos:realtime-connected", () => {
    realtimeConnected = true;
    refreshMarkers();
  });
  document.addEventListener("sos:location-sync", synchronize);
  map.on("move", refreshMarkers);
  void synchronize();
  window.setInterval(() => {
    for (const [key, item] of markers) {
      if (item.location.expiresAt && Date.now() >= Date.parse(item.location.expiresAt)) {
        if (item.freshTimer) window.clearTimeout(item.freshTimer);
        cancelAddressLookup(item);
        item.marker.remove();
        item.indicator.remove();
        markers.delete(key);
      }
    }
    refreshMarkers();
  }, 1000);
}
