import { safetyCircleService } from "../services/safetyCircleService.js";
import { getVisibleSafetyCircleIds } from "../utils/safetyCircleMapPreferences.js";

const keyFor = (state) => `${state.circleId}:${state.userId}`;
const initialsFor = (name) => String(name || "?").trim().split(/\s+/)
  .filter(Boolean).slice(0, 2).map((part) => part[0].toUpperCase()).join("") || "?";

export function mountSafetyCircleMapOverlay(root, map, userId) {
  const status = root.querySelector("[data-circle-overlay-status]");
  const indicators = root.querySelector("[data-circle-indicators]");
  const markers = new Map();
  let visibleCircleIds = getVisibleSafetyCircleIds(userId);
  let requestSequence = 0;
  let pendingEvents = null;

  function clear() {
    for (const item of markers.values()) {
      if (item.freshTimer) window.clearTimeout(item.freshTimer);
      item.marker.remove();
      item.indicator.remove();
    }
    markers.clear();
  }

  function popupFor(location) {
    const panel = document.createElement("div");
    panel.className = "map-circle-popup";
    const name = document.createElement("strong");
    name.textContent = location.displayName || "Circle member";
    const detail = document.createElement("span");
    const fresh = Date.now() <= Date.parse(location.freshUntil);
    detail.textContent = `${fresh ? "Live" : "Stale"} · ${new Date(location.capturedAt).toLocaleString()}`;
    panel.append(name, detail);
    if (location.accuracy != null) {
      const accuracy = document.createElement("span");
      accuracy.textContent = `Accuracy ±${Math.round(location.accuracy)} m`;
      panel.append(accuracy);
    }
    return panel;
  }

  function refreshMarkers() {
    const canvas = map.getCanvas();
    const width = canvas.clientWidth;
    const height = canvas.clientHeight;
    for (const item of markers.values()) {
      const location = item.location;
      const fresh = Date.now() <= Date.parse(location.freshUntil);
      item.element.classList.toggle("map-circle-marker--stale", !fresh);
      item.indicator.classList.toggle("map-circle-indicator--stale", !fresh);
      if (item.lastFresh !== fresh || item.lastCapturedAt !== location.capturedAt) {
        item.marker.getPopup().setDOMContent(popupFor(location));
        item.lastFresh = fresh;
        item.lastCapturedAt = location.capturedAt;
      }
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
      element.textContent = initialsFor(location.displayName);
      element.setAttribute("aria-label", `${location.displayName || "Circle member"} location`);
      const popup = new window.mapboxgl.Popup({ offset: 22 })
        .setDOMContent(popupFor(location));
      const marker = new window.mapboxgl.Marker({ element })
        .setLngLat([location.longitude, location.latitude]).setPopup(popup).addTo(map);
      const indicator = document.createElement("button");
      indicator.type = "button";
      indicator.className = "map-circle-indicator";
      indicator.textContent = initialsFor(location.displayName);
      indicator.title = `Show ${location.displayName || "circle member"} on map`;
      indicator.addEventListener("click", () => {
        map.flyTo({ center: [item.location.longitude, item.location.latitude],
          zoom: Math.max(map.getZoom(), 12), essential: true });
        marker.togglePopup();
      });
      indicators.append(indicator);
      item = { marker, element, indicator, location };
      markers.set(key, item);
    }
    item.location = location;
    item.marker.setLngLat([location.longitude, location.latitude]);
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
    item.marker.remove();
    item.indicator.remove();
    markers.delete(key);
    refreshMarkers();
  }

  function removeCircle(circleId) {
    for (const [key, item] of markers) {
      if (item.location.circleId !== circleId) continue;
      if (item.freshTimer) window.clearTimeout(item.freshTimer);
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
  document.addEventListener("sos:location-sync", synchronize);
  map.on("move", refreshMarkers);
  void synchronize();
  window.setInterval(() => {
    for (const [key, item] of markers) {
      if (item.location.expiresAt && Date.now() >= Date.parse(item.location.expiresAt)) {
        if (item.freshTimer) window.clearTimeout(item.freshTimer);
        item.marker.remove();
        item.indicator.remove();
        markers.delete(key);
      }
    }
    refreshMarkers();
  }, 10000);
}
