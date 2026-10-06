import { safetyCircleService } from "../services/safetyCircleService.js";

const OVERLAY_PREFERENCE_KEY = "sos:safety-circle-map-overlay";
const keyFor = (state) => `${state.circleId}:${state.userId}`;
const initialsFor = (name) => String(name || "?").trim().split(/\s+/)
  .filter(Boolean).slice(0, 2).map((part) => part[0].toUpperCase()).join("") || "?";

export function mountSafetyCircleMapOverlay(root, map, userId) {
  const control = root.querySelector("[data-circle-overlay-control]");
  const toggle = root.querySelector("[data-circle-overlay]");
  const count = root.querySelector("[data-circle-count]");
  const status = root.querySelector("[data-circle-overlay-status]");
  const indicators = root.querySelector("[data-circle-indicators]");
  const markers = new Map();
  let requestSequence = 0;
  let pendingEvents = null;
  control.hidden = false;

  try {
    const preference = JSON.parse(sessionStorage.getItem(OVERLAY_PREFERENCE_KEY) || "null");
    toggle.checked = preference?.userId === userId && preference.enabled === true;
  } catch {
    toggle.checked = false;
  }

  function clear() {
    for (const item of markers.values()) {
      if (item.freshTimer) window.clearTimeout(item.freshTimer);
      item.marker.remove();
      item.indicator.remove();
    }
    markers.clear();
    count.textContent = "0";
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
    count.textContent = String(markers.size);
  }

  function upsert(location) {
    if (!toggle.checked || !location?.circleId || !location?.userId) return;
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
    if (!toggle.checked) return;
    const sequence = ++requestSequence;
    const queued = [];
    pendingEvents = queued;
    status.hidden = false;
    status.textContent = "Loading circle locations…";
    try {
      const locations = await safetyCircleService.getLiveLocations();
      if (sequence !== requestSequence || !toggle.checked) return;
      clear();
      for (const location of locations) upsert(location);
      for (const event of queued) event();
      pendingEvents = null;
      status.textContent = locations.length ? "" : "No active circle locations.";
      status.hidden = locations.length > 0;
    } catch {
      if (sequence !== requestSequence || !toggle.checked) return;
      clear();
      pendingEvents = null;
      status.textContent = "Could not load circle locations. Toggle the overlay to retry.";
    }
  }

  toggle.addEventListener("change", () => {
    try {
      sessionStorage.setItem(OVERLAY_PREFERENCE_KEY,
        JSON.stringify({ userId, enabled: toggle.checked }));
    } catch {
      // The overlay still works for this page if browser storage is unavailable.
    }
    if (toggle.checked) void synchronize();
    else {
      ++requestSequence;
      pendingEvents = null;
      clear();
      status.hidden = true;
    }
  });
  document.addEventListener("sos:location-updated", (event) => {
    if (!toggle.checked) return;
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
  if (toggle.checked) void synchronize();
  window.setInterval(() => {
    if (!toggle.checked) return;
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
