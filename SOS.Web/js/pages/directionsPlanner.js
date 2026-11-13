import { mapService } from "../services/mapService.js";

const SOURCE_ID = "navigation-directions-source";
const LAYER_ID = "navigation-directions-line";
const MINIMUM_SEARCH_LENGTH = 2;

export function mountDirectionsPlanner(root, map) {
  const container = root.querySelector(".map-canvas-wrap");
  if (!container) throw new Error("The map directions container is unavailable.");

  const panel = document.createElement("aside");
  panel.className = "directions-panel";
  panel.setAttribute("aria-label", "Route planner");
  panel.setAttribute("aria-hidden", "true");
  panel.inert = true;
  panel.innerHTML = `
    <header class="directions-panel__header">
      <div>
        <span class="directions-panel__eyebrow">Driving directions</span>
        <strong>Plan your route</strong>
      </div>
      <button type="button" data-directions-close aria-label="Close directions">&times;</button>
    </header>
    <div class="directions-panel__fields">
      <form class="directions-field" data-directions-origin-form role="search">
        <span class="directions-field__marker directions-field__marker--origin" aria-hidden="true"></span>
        <label class="sr-only" for="directions-origin-input">Starting point</label>
        <input
          id="directions-origin-input"
          type="search"
          autocomplete="off"
          placeholder="Choose a starting point"
          data-directions-origin-input
        >
        <button type="submit" aria-label="Search starting point">
          <span aria-hidden="true">⌕</span>
        </button>
      </form>
      <button class="directions-swap" type="button" data-directions-swap
        aria-label="Swap origin and destination" disabled>⇅</button>
      <div class="directions-field directions-field--destination">
        <span class="directions-field__marker directions-field__marker--destination" aria-hidden="true"></span>
        <label class="sr-only" for="directions-destination-input">Destination</label>
        <input id="directions-destination-input" type="text" readonly
          placeholder="Select a destination on the map" data-directions-destination-input>
      </div>
    </div>
    <button class="directions-current" type="button" data-directions-current>
      <span aria-hidden="true">◎</span>
      <span>Use my current location</span>
    </button>
    <div class="directions-origin-results" data-directions-origin-results hidden></div>
    <p class="directions-panel__status" data-directions-status role="status"></p>
    <div class="directions-summary" data-directions-summary hidden>
      <div class="directions-summary__metrics">
        <strong data-directions-duration></strong>
        <span data-directions-distance></span>
      </div>
      <p data-directions-arrival></p>
      <h3>Turn-by-turn directions</h3>
      <ol data-directions-steps></ol>
    </div>`;
  container.append(panel);

  const find = (selector) => panel.querySelector(selector);
  const originForm = find("[data-directions-origin-form]");
  const originInput = find("[data-directions-origin-input]");
  const destinationInput = find("[data-directions-destination-input]");
  const originResults = find("[data-directions-origin-results]");
  const status = find("[data-directions-status]");
  const summary = find("[data-directions-summary]");
  const currentLocationButton = find("[data-directions-current]");
  const swapButton = find("[data-directions-swap]");

  let origin = null;
  let destination = null;
  let originLabel = "";
  let destinationLabel = "";
  let originMarker = null;
  let destinationMarker = null;
  let routeRequestRevision = 0;
  let originSearchRevision = 0;
  let searchTimer = null;

  function open() {
    root.classList.add("is-directions-open");
    panel.classList.add("is-open");
    panel.setAttribute("aria-hidden", "false");
    panel.inert = false;
    window.setTimeout(() => {
      if (panel.classList.contains("is-open")) {
        originInput.focus({ preventScroll: true });
      }
    }, 180);
  }

  function clearRenderedRoute() {
    map.getSource(SOURCE_ID)?.setData({
      type: "Feature",
      properties: {},
      geometry: { type: "LineString", coordinates: [] },
    });
    summary.hidden = true;
    find("[data-directions-steps]").replaceChildren();
  }

  function invalidateRoute() {
    routeRequestRevision += 1;
    clearRenderedRoute();
  }

  function clearOriginResults() {
    originResults.replaceChildren();
    originResults.hidden = true;
  }

  function refreshMarkers() {
    originMarker?.remove();
    destinationMarker?.remove();
    originMarker = origin
      ? new window.mapboxgl.Marker({ color: "#2563eb" })
          .setLngLat([origin.longitude, origin.latitude]).addTo(map)
      : null;
    destinationMarker = destination
      ? new window.mapboxgl.Marker({ color: "#dc2626" })
          .setLngLat([destination.longitude, destination.latitude]).addTo(map)
      : null;
  }

  function setOrigin(point, label) {
    origin = { latitude: Number(point.latitude), longitude: Number(point.longitude) };
    originLabel = label || "Selected starting point";
    originInput.value = originLabel;
    swapButton.disabled = !destination;
    invalidateRoute();
    clearOriginResults();
    refreshMarkers();
  }

  function setDestination(
    point,
    label = "Selected destination",
    { useCurrentLocation: autoLocate = false } = {},
  ) {
    destination = { latitude: Number(point.latitude), longitude: Number(point.longitude) };
    destinationLabel = label;
    destinationInput.value = destinationLabel;
    swapButton.disabled = !origin;
    invalidateRoute();
    refreshMarkers();
    status.textContent = origin
      ? "Updating route..."
      : "Choose your current location or search for a starting point.";
    open();
    if (origin) void calculate();
    else if (autoLocate) useCurrentLocation();
  }

  function renderOriginResults(results) {
    clearOriginResults();
    if (!results.length) {
      status.textContent = "No starting points matched your search.";
      return;
    }

    const fragment = document.createDocumentFragment();
    results.forEach((place) => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "directions-origin-result";
      const title = document.createElement("strong");
      title.textContent = place.name || place.display || "Location";
      const address = document.createElement("span");
      address.textContent = place.address || place.display || "";
      button.append(title, address);
      button.addEventListener("click", () => void selectOriginSuggestion(place));
      fragment.append(button);
    });
    originResults.append(fragment);
    originResults.hidden = false;
    status.textContent = "Select a starting point from the results.";
  }

  async function searchOrigin() {
    if (searchTimer !== null) window.clearTimeout(searchTimer);
    searchTimer = null;
    const query = originInput.value.trim();
    if (query.length < MINIMUM_SEARCH_LENGTH) {
      originSearchRevision += 1;
      clearOriginResults();
      status.textContent = "Enter at least 2 characters to search for a starting point.";
      return;
    }

    const revision = ++originSearchRevision;
    originInput.setAttribute("aria-busy", "true");
    status.textContent = "Searching for starting points...";
    try {
      const results = await mapService.searchPlaces(query);
      if (revision !== originSearchRevision) return;
      renderOriginResults(results);
    } catch (error) {
      if (revision === originSearchRevision) {
        clearOriginResults();
        status.textContent = error?.message || "Unable to search for a starting point.";
      }
    } finally {
      if (revision === originSearchRevision) originInput.removeAttribute("aria-busy");
    }
  }

  async function selectOriginSuggestion(place) {
    const revision = ++originSearchRevision;
    clearOriginResults();
    status.textContent = "Loading the starting point...";
    try {
      const detail = await mapService.loadPlaceDetail(place.refId);
      if (revision !== originSearchRevision) return;
      setOrigin(
        { latitude: detail.latitude, longitude: detail.longitude },
        detail.name || place.name || detail.display || place.display,
      );
      status.textContent = destination ? "Calculating route..." : "Starting point selected.";
      if (destination) await calculate();
    } catch (error) {
      if (revision === originSearchRevision) {
        status.textContent = error?.message || "Unable to load this starting point.";
      }
    }
  }

  function renderRoute(route) {
    const coordinates = route.geometry?.coordinates;
    if (!Array.isArray(coordinates) || coordinates.length < 2) {
      throw new Error("The route does not contain valid coordinates.");
    }
    const feature = {
      type: "Feature",
      properties: {},
      geometry: { type: "LineString", coordinates },
    };
    if (map.getSource(SOURCE_ID)) map.getSource(SOURCE_ID).setData(feature);
    else map.addSource(SOURCE_ID, { type: "geojson", data: feature });
    if (!map.getLayer(LAYER_ID)) {
      map.addLayer({
        id: LAYER_ID,
        type: "line",
        source: SOURCE_ID,
        layout: { "line-join": "round", "line-cap": "round" },
        paint: {
          "line-color": "#2563eb",
          "line-width": 6,
          "line-opacity": 0.92,
        },
      });
    }
    const bounds = new window.mapboxgl.LngLatBounds(coordinates[0], coordinates[0]);
    coordinates.forEach((point) => bounds.extend(point));
    const compact = window.matchMedia("(max-width: 640px)").matches;
    map.fitBounds(bounds, {
      padding: compact
        ? { top: 72, right: 40, bottom: 72, left: 40 }
        : { top: 72, right: 72, bottom: 72, left: 430 },
      maxZoom: 16,
      duration: 800,
    });
  }

  function formatDuration(seconds) {
    const minutes = Math.max(1, Math.ceil(Number(seconds) / 60));
    if (minutes < 60) return `${minutes} min`;
    const remaining = minutes % 60;
    return `${Math.floor(minutes / 60)} hr${remaining ? ` ${remaining} min` : ""}`;
  }

  function renderSummary(route) {
    summary.hidden = false;
    find("[data-directions-duration]").textContent = formatDuration(route.durationSeconds);
    find("[data-directions-distance]").textContent =
      `${(Number(route.distanceMeters) / 1000).toFixed(1)} km`;
    const arrival = new Date(route.estimatedArrivalAt);
    find("[data-directions-arrival]").textContent = Number.isNaN(arrival.getTime())
      ? ""
      : `Estimated arrival: ${arrival.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })}`;
    const stepsList = find("[data-directions-steps]");
    stepsList.replaceChildren();
    (route.steps || []).forEach((step) => {
      const item = document.createElement("li");
      const instruction = document.createElement("span");
      instruction.textContent = step.instruction || "Continue";
      const distance = document.createElement("small");
      distance.textContent = `${Math.round(step.distanceMeters)} m`;
      item.append(instruction, distance);
      stepsList.append(item);
    });
  }

  async function calculate() {
    if (!origin || !destination) {
      status.textContent = "Choose a starting point and destination first.";
      return;
    }
    const revision = ++routeRequestRevision;
    currentLocationButton.disabled = true;
    swapButton.disabled = true;
    clearRenderedRoute();
    status.textContent = "Calculating route...";
    try {
      const route = await mapService.getDirections(origin, destination);
      if (revision !== routeRequestRevision) return;
      renderRoute(route);
      renderSummary(route);
      status.textContent = "Route ready.";
    } catch (error) {
      if (revision === routeRequestRevision) {
        status.textContent = error?.message || "Unable to calculate a route.";
      }
    } finally {
      if (revision === routeRequestRevision) {
        currentLocationButton.disabled = false;
        swapButton.disabled = !origin || !destination;
      }
    }
  }

  function useCurrentLocation() {
    if (!navigator.geolocation) {
      status.textContent = "This browser does not support location services.";
      return;
    }
    const revision = ++originSearchRevision;
    clearOriginResults();
    currentLocationButton.disabled = true;
    status.textContent = "Finding your current location...";
    navigator.geolocation.getCurrentPosition(
      (position) => {
        if (!panel.classList.contains("is-open") || revision !== originSearchRevision) return;
        currentLocationButton.disabled = false;
        setOrigin(
          {
            latitude: position.coords.latitude,
            longitude: position.coords.longitude,
          },
          "My current location",
        );
        status.textContent = destination ? "Calculating route..." : "Current location selected.";
        if (destination) void calculate();
      },
      (error) => {
        if (revision !== originSearchRevision) return;
        currentLocationButton.disabled = false;
        status.textContent = error.code === 1
          ? "Location permission was not granted. Search for a starting point instead."
          : "Unable to determine your current location.";
      },
      { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 },
    );
  }

  function swapRoutePoints() {
    if (!origin || !destination) return;
    const previousOrigin = origin;
    const previousOriginLabel = originLabel;
    origin = destination;
    originLabel = destinationLabel;
    destination = previousOrigin;
    destinationLabel = previousOriginLabel;
    originInput.value = originLabel;
    destinationInput.value = destinationLabel;
    invalidateRoute();
    refreshMarkers();
    void calculate();
  }

  function close() {
    routeRequestRevision += 1;
    originSearchRevision += 1;
    if (searchTimer !== null) window.clearTimeout(searchTimer);
    searchTimer = null;
    clearRenderedRoute();
    clearOriginResults();
    origin = null;
    destination = null;
    originLabel = "";
    destinationLabel = "";
    originInput.value = "";
    destinationInput.value = "";
    originMarker?.remove();
    destinationMarker?.remove();
    originMarker = null;
    destinationMarker = null;
    currentLocationButton.disabled = false;
    swapButton.disabled = true;
    status.textContent = "";
    panel.classList.remove("is-open");
    panel.setAttribute("aria-hidden", "true");
    panel.inert = true;
    root.classList.remove("is-directions-open");
  }

  originForm.addEventListener("submit", (event) => {
    event.preventDefault();
    void searchOrigin();
  });
  originInput.addEventListener("input", () => {
    origin = null;
    originLabel = "";
    refreshMarkers();
    swapButton.disabled = true;
    invalidateRoute();
    if (searchTimer !== null) window.clearTimeout(searchTimer);
    const query = originInput.value.trim();
    if (query.length < MINIMUM_SEARCH_LENGTH) {
      originSearchRevision += 1;
      clearOriginResults();
      status.textContent = query
        ? "Enter at least 2 characters to search."
        : "Choose your current location or search for a starting point.";
      return;
    }
    searchTimer = window.setTimeout(() => void searchOrigin(), 350);
  });
  find("[data-directions-close]").addEventListener("click", close);
  currentLocationButton.addEventListener("click", useCurrentLocation);
  swapButton.addEventListener("click", swapRoutePoints);

  return {
    setDestination,
    close,
    get isPicking() { return false; },
    dispose() {
      close();
      panel.remove();
      if (map.getLayer(LAYER_ID)) map.removeLayer(LAYER_ID);
      if (map.getSource(SOURCE_ID)) map.removeSource(SOURCE_ID);
    },
  };
}
