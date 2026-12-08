import { mapService } from "../services/mapService.js";
import { distanceMeters } from "../utils/geoDistance.js";

const SOURCE_ID = "navigation-directions-source";
const LAYER_ID = "navigation-directions-line";
const ALTERNATIVE_LAYER_ID = "navigation-directions-alternatives";
const MINIMUM_SEARCH_LENGTH = 2;
const MINIMUM_ROUTE_DISTANCE_METERS = 10;
const ROUTE_ACCURACY_TARGET_METERS = 30;

<<<<<<< HEAD
function locationOverlapsDestination(position, destination) {
  if (!destination) return false;
  const latitude = Number(position?.coords?.latitude);
  const longitude = Number(position?.coords?.longitude);
  const targetLatitude = Number(destination.latitude);
  const targetLongitude = Number(destination.longitude);
  if (![latitude, longitude, targetLatitude, targetLongitude].every(Number.isFinite)) {
    return false;
  }
  const radians = Math.PI / 180;
  const deltaLatitude = (targetLatitude - latitude) * radians;
  const deltaLongitude = (targetLongitude - longitude) * radians;
  const arc = Math.sin(deltaLatitude / 2) ** 2
    + Math.cos(latitude * radians) * Math.cos(targetLatitude * radians)
      * Math.sin(deltaLongitude / 2) ** 2;
  const distance = 6371000 * 2 * Math.atan2(Math.sqrt(arc), Math.sqrt(1 - arc));
  const accuracy = Number(position.coords.accuracy);
  return distance <= Math.max(10, Number.isFinite(accuracy) && accuracy >= 0 ? accuracy : 0);
}

export async function resolveCurrentPosition(geolocation, destination = null) {
=======
export async function resolveCurrentPosition(geolocation, { forDirections = false } = {}) {
>>>>>>> 49c5b0bad344ac59db34eb3f74fb3c53c1a92ef6
  if (!geolocation?.getCurrentPosition) {
    throw Object.assign(new Error("Location services are unavailable."), { code: 0 });
  }

  const request = (options) => new Promise((resolve, reject) => {
    geolocation.getCurrentPosition(resolve, reject, options);
  });
  const standardOptions = {
    enableHighAccuracy: false,
    timeout: forDirections ? 8_000 : 15_000,
    maximumAge: forDirections ? 0 : 60_000,
  };
  const preciseOptions = {
    enableHighAccuracy: true,
    timeout: forDirections ? 12_000 : 20_000,
    maximumAge: 0,
  };

  let position;
  try {
<<<<<<< HEAD
    // Network/cached positioning is faster and more reliable on desktop devices without GPS.
    const position = await request({
      enableHighAccuracy: false,
      timeout: 15_000,
      maximumAge: 60_000,
    });
    if (!locationOverlapsDestination(position, destination)) return position;
  } catch (error) {
    if (error?.code === 1) throw error;
  }
  const position = await request({
    enableHighAccuracy: true,
    timeout: 20_000,
    maximumAge: 0,
  });
  if (locationOverlapsDestination(position, destination)) {
    throw Object.assign(
      new Error("Your estimated location overlaps the destination. Try your current location again or pick a starting point on the map."),
      { code: "LOCATION_OVERLAP" },
    );
=======
    position = await request(forDirections ? preciseOptions : standardOptions);
  } catch (error) {
    if (error?.code === 1) throw error;
    return request(forDirections ? standardOptions : preciseOptions);
  }

  const accuracy = position.coords.accuracy;
  if (!forDirections || !Number.isFinite(accuracy) || accuracy <= ROUTE_ACCURACY_TARGET_METERS) return position;
  try {
    const refined = await request({ ...preciseOptions, timeout: 5_000 });
    if (refined.coords.accuracy < accuracy) return refined;
  } catch (error) {
    if (error?.code === 1) throw error;
    // A refinement failure can still leave a usable first estimate.
>>>>>>> 49c5b0bad344ac59db34eb3f74fb3c53c1a92ef6
  }
  return position;
}

export function mountDirectionsPlanner(root, map, options = {}) {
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
    <div class="directions-map-pickers" aria-label="Choose route points on the map">
      <button type="button" data-directions-pick-origin aria-pressed="false">
        <span aria-hidden="true">◎</span>
        <span>Pick start on map</span>
      </button>
      <button type="button" data-directions-pick-destination aria-pressed="false">
        <span aria-hidden="true">⌖</span>
        <span>Pick destination on map</span>
      </button>
    </div>
    <div class="directions-origin-results" data-directions-origin-results hidden></div>
    <p class="directions-panel__status" data-directions-status role="status"></p>
    <section class="directions-options" data-directions-options hidden>
      <h3>Route options</h3>
      <p data-directions-recommendation></p>
      <div data-directions-option-list></div>
    </section>
    <div class="directions-summary" data-directions-summary hidden>
      <div class="directions-summary__metrics">
        <strong data-directions-duration></strong>
        <span data-directions-distance></span>
      </div>
      <p data-directions-arrival></p>
      <section class="directions-risk" data-directions-risk hidden aria-live="polite">
        <div class="directions-risk__header">
          <div>
            <span>Route risk</span>
            <strong data-directions-risk-score></strong>
          </div>
          <span class="directions-risk__level" data-directions-risk-level></span>
        </div>
        <p class="directions-risk__summary" data-directions-risk-summary></p>
        <ul class="directions-risk__warnings" data-directions-risk-warnings></ul>
        <small>Estimated from active public reports. This does not guarantee that a route is safe.</small>
      </section>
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
  const pickOriginButton = find("[data-directions-pick-origin]");
  const pickDestinationButton = find("[data-directions-pick-destination]");

  let origin = null;
  let destination = null;
  let originLabel = "";
  let destinationLabel = "";
  let originMarker = null;
  let destinationMarker = null;
  let routeRequestRevision = 0;
  let originSearchRevision = 0;
  let searchTimer = null;
  let routeCandidates = [];
  let selectedRouteId = null;
  let pickingPoint = null;

  function open() {
    options.onOpen?.();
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
      type: "FeatureCollection",
      features: [],
    });
    routeCandidates = [];
    selectedRouteId = null;
    find("[data-directions-options]").hidden = true;
    find("[data-directions-option-list]").replaceChildren();
    summary.hidden = true;
    find("[data-directions-steps]").replaceChildren();
    find("[data-directions-risk]").hidden = true;
    find("[data-directions-risk-warnings]").replaceChildren();
  }

  function invalidateRoute() {
    routeRequestRevision += 1;
    clearRenderedRoute();
  }

  function clearOriginResults() {
    originResults.replaceChildren();
    originResults.hidden = true;
  }

  function cancelOriginLookup() {
    originSearchRevision += 1;
    if (searchTimer !== null) window.clearTimeout(searchTimer);
    searchTimer = null;
    originInput.removeAttribute("aria-busy");
    currentLocationButton.disabled = false;
  }

  function stopMapPicking(message = "") {
    pickingPoint = null;
    root.classList.remove("is-directions-picking");
    pickOriginButton.classList.remove("is-active");
    pickDestinationButton.classList.remove("is-active");
    pickOriginButton.setAttribute("aria-pressed", "false");
    pickDestinationButton.setAttribute("aria-pressed", "false");
    if (message) status.textContent = message;
  }

  function beginMapPicking(pointType) {
    if (pickingPoint === pointType) {
      stopMapPicking("Map selection cancelled.");
      return;
    }

    cancelOriginLookup();
    clearOriginResults();
    pickingPoint = pointType;
    root.classList.add("is-directions-picking");
    const pickingOrigin = pointType === "origin";
    pickOriginButton.classList.toggle("is-active", pickingOrigin);
    pickDestinationButton.classList.toggle("is-active", !pickingOrigin);
    pickOriginButton.setAttribute("aria-pressed", String(pickingOrigin));
    pickDestinationButton.setAttribute("aria-pressed", String(!pickingOrigin));
    status.textContent = pickingOrigin
      ? "Click the map to choose your starting point. Press Esc to cancel."
      : "Click the map to choose your destination. Press Esc to cancel.";
  }

  function handleMapClick(event) {
    if (!pickingPoint) return;
    const pointType = pickingPoint;
    const latitude = Number(event.lngLat.lat.toFixed(6));
    const longitude = Number(event.lngLat.lng.toFixed(6));
    const label = `Map point (${latitude.toFixed(5)}, ${longitude.toFixed(5)})`;
    stopMapPicking();

    if (pointType === "origin") {
      setOrigin({ latitude, longitude }, label);
      status.textContent = destination ? "Calculating route..." : "Starting point selected on the map.";
      if (destination) void calculate();
      return;
    }

    setDestination({ latitude, longitude }, label);
    status.textContent = origin ? "Calculating route..." : "Destination selected on the map.";
  }

  function handleKeyDown(event) {
    if (event.key === "Escape" && pickingPoint) {
      stopMapPicking("Map selection cancelled.");
    }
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
    if (pickingPoint) stopMapPicking();
    origin = {
      latitude: Number(point.latitude),
      longitude: Number(point.longitude),
      accuracy: point.accuracy,
    };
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
    if (pickingPoint) stopMapPicking();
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
    if (pickingPoint) stopMapPicking();
    cancelOriginLookup();
    const query = originInput.value.trim();
    if (query.length < MINIMUM_SEARCH_LENGTH) {
      clearOriginResults();
      status.textContent = "Enter at least 2 characters to search for a starting point.";
      return;
    }

    const revision = originSearchRevision;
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
    cancelOriginLookup();
    const revision = originSearchRevision;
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

  function renderRoutes(candidates, activeRouteId) {
    const features = candidates.map((candidate) => {
      const coordinates = candidate.route?.geometry?.coordinates;
      if (!Array.isArray(coordinates) || coordinates.length < 2) {
        throw new Error("A route option does not contain valid coordinates.");
      }
      return {
        type: "Feature",
        properties: {
          routeId: candidate.routeId,
          selected: candidate.routeId === activeRouteId,
        },
        geometry: { type: "LineString", coordinates },
      };
    });
    const data = { type: "FeatureCollection", features };
    if (map.getSource(SOURCE_ID)) map.getSource(SOURCE_ID).setData(data);
    else map.addSource(SOURCE_ID, { type: "geojson", data });
    if (!map.getLayer(ALTERNATIVE_LAYER_ID)) {
      map.addLayer({
        id: ALTERNATIVE_LAYER_ID,
        type: "line",
        source: SOURCE_ID,
        filter: ["==", ["get", "selected"], false],
        layout: { "line-join": "round", "line-cap": "round" },
        paint: {
          "line-color": "#64748b",
          "line-width": 5,
          "line-opacity": 0.58,
        },
      });
    }
    if (!map.getLayer(LAYER_ID)) {
      map.addLayer({
        id: LAYER_ID,
        type: "line",
        source: SOURCE_ID,
        filter: ["==", ["get", "selected"], true],
        layout: { "line-join": "round", "line-cap": "round" },
        paint: {
          "line-color": "#2563eb",
          "line-width": 6,
          "line-opacity": 0.92,
        },
      });
    }
    const selected = features.find((feature) => feature.properties.routeId === activeRouteId);
    const coordinates = selected?.geometry?.coordinates;
    if (!coordinates) return;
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

  function renderRiskAssessment(assessment) {
    const risk = find("[data-directions-risk]");
    const score = Number(assessment?.riskScore);
    const warnings = Array.isArray(assessment?.warnings) ? assessment.warnings : [];
    const allowedLevels = new Set(["low", "medium", "high", "critical"]);
    const levelValue = String(assessment?.riskLevel || "low").toLowerCase();
    const level = allowedLevels.has(levelValue) ? levelValue : "low";

    risk.dataset.level = level;
    find("[data-directions-risk-score]").textContent =
      `${Number.isFinite(score) ? Math.round(score) : 0}/100`;
    find("[data-directions-risk-level]").textContent = level;
    find("[data-directions-risk-summary]").textContent = warnings.length
      ? `${warnings.length} active hazard${warnings.length === 1 ? "" : "s"} detected along this route.`
      : "No active public hazards were detected along this route.";

    const warningList = find("[data-directions-risk-warnings]");
    warningList.replaceChildren();
    warnings.forEach((warning) => {
      const item = document.createElement("li");
      const heading = document.createElement("strong");
      heading.textContent = warning.name || "Reported hazard";
      const message = document.createElement("span");
      message.textContent = warning.message || "This route is exposed to a reported hazard.";
      item.append(heading, message);
      warningList.append(item);
    });
    risk.hidden = false;
  }

  function selectRouteOption(routeId) {
    const candidate = routeCandidates.find((item) => item.routeId === routeId);
    if (!candidate) return;
    selectedRouteId = routeId;
    renderRoutes(routeCandidates, routeId);
    renderSummary(candidate.route);
    renderRiskAssessment(candidate.riskAssessment);
    const warningCount = Array.isArray(candidate.riskAssessment?.warnings)
      ? candidate.riskAssessment.warnings.length
      : 0;
    const warningText = warningCount
      ? ` with ${warningCount} risk warning${warningCount === 1 ? "" : "s"}`
      : "";
    status.textContent =
      `${candidate.isRecommended ? "Recommended" : "Alternative"} route selected${warningText}.`;
    find("[data-directions-option-list]")
      .querySelectorAll("[data-route-id]")
      .forEach((button) => {
        const selected = button.dataset.routeId === routeId;
        button.classList.toggle("is-selected", selected);
        button.setAttribute("aria-pressed", String(selected));
      });
  }

  function renderRouteOptions(result) {
    const options = find("[data-directions-options]");
    const list = find("[data-directions-option-list]");
    find("[data-directions-recommendation]").textContent = result.recommendationReason || "";
    list.replaceChildren();

    routeCandidates.forEach((candidate, index) => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "directions-option";
      button.dataset.routeId = candidate.routeId;
      button.setAttribute("aria-pressed", "false");

      const header = document.createElement("span");
      header.className = "directions-option__header";
      const name = document.createElement("strong");
      const isShortest = Number(candidate.additionalDistanceMeters) <= 0;
      name.textContent = candidate.isRecommended
        ? isShortest ? "Shortest route" : "Recommended safer route"
        : isShortest ? "Shortest route" : `Safer alternative ${index + 1}`;
      const risk = document.createElement("b");
      risk.textContent = `Risk ${Math.round(Number(candidate.riskAssessment?.riskScore) || 0)}/100`;
      header.append(name, risk);

      const metrics = document.createElement("span");
      metrics.textContent = `${formatDuration(candidate.route.durationSeconds)} · ${(Number(candidate.route.distanceMeters) / 1000).toFixed(1)} km`;
      button.append(header, metrics);
      if (Number(candidate.additionalDurationSeconds) > 0) {
        const detour = document.createElement("small");
        detour.textContent = `About ${formatDuration(candidate.additionalDurationSeconds)} slower than the shortest route`;
        button.append(detour);
      }
      button.addEventListener("click", () => selectRouteOption(candidate.routeId));
      list.append(button);
    });
    options.hidden = false;
  }

  async function calculate() {
    if (!origin || !destination) {
      status.textContent = "Choose a starting point and destination first.";
      return;
    }
    if (distanceMeters(origin, destination) < MINIMUM_ROUTE_DISTANCE_METERS) {
      invalidateRoute();
      currentLocationButton.disabled = false;
      const accuracy = origin.accuracy ?? destination.accuracy;
      status.textContent = accuracy > MINIMUM_ROUTE_DISTANCE_METERS
        ? "Your estimated location overlaps the destination. Try your current location again or pick a starting point on the map."
        : "The starting point is less than 10 m from the destination. Pick a different starting point to get directions.";
      return;
    }
    const revision = ++routeRequestRevision;
    currentLocationButton.disabled = true;
    swapButton.disabled = true;
    clearRenderedRoute();
    status.textContent = "Calculating route...";
    try {
      const result = await mapService.getSafeDirections(origin, destination);
      if (revision !== routeRequestRevision) return;
      routeCandidates = Array.isArray(result?.routes) ? result.routes : [];
      if (!routeCandidates.length) throw new Error("The safe route response is invalid.");
      const recommended = routeCandidates.find(
        (candidate) => candidate.routeId === result.recommendedRouteId,
      ) || routeCandidates[0];
      renderRouteOptions(result);
      selectRouteOption(recommended.routeId);
      const warningCount = Array.isArray(recommended.riskAssessment?.warnings)
        ? recommended.riskAssessment.warnings.length
        : 0;
      status.textContent = warningCount
        ? `Recommended route has ${warningCount} risk warning${warningCount === 1 ? "" : "s"}.`
        : routeCandidates.length > 1
          ? "Recommended route is ready."
          : "Shortest route is ready. No active public hazards were detected.";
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

  async function useCurrentLocation() {
    if (pickingPoint) stopMapPicking();
    if (!navigator.geolocation) {
      status.textContent = "This browser does not support location services.";
      return;
    }
    cancelOriginLookup();
    const revision = originSearchRevision;
    clearOriginResults();
    currentLocationButton.disabled = true;
    status.textContent = "Finding your current location...";
    try {
<<<<<<< HEAD
      const position = await resolveCurrentPosition(navigator.geolocation, destination);
=======
      const { coords } = await resolveCurrentPosition(navigator.geolocation, { forDirections: true });
>>>>>>> 49c5b0bad344ac59db34eb3f74fb3c53c1a92ef6
      if (!panel.classList.contains("is-open") || revision !== originSearchRevision) return;
      const label = Number.isFinite(coords.accuracy) && coords.accuracy > 0
        ? `My current location (±${Math.ceil(coords.accuracy)} m)`
        : "My current location";
      setOrigin(coords, label);
      status.textContent = destination ? "Calculating route..." : "Current location selected.";
      if (destination) await calculate();
    } catch (error) {
      if (revision !== originSearchRevision) return;
      status.textContent = error?.code === "LOCATION_OVERLAP"
        ? error.message
        : error?.code === 1
          ? "Location permission was not granted. Allow location access for this site and try again."
          : error?.code === 3
            ? "Location request timed out. Enable device location services or search for a starting point."
            : "Location is unavailable. Enable device location services or search for a starting point.";
    } finally {
      if (revision === originSearchRevision) currentLocationButton.disabled = false;
    }
  }

  function swapRoutePoints() {
    if (!origin || !destination) return;
    if (pickingPoint) stopMapPicking();
    cancelOriginLookup();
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
    cancelOriginLookup();
    stopMapPicking();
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
    if (pickingPoint) stopMapPicking();
    cancelOriginLookup();
    origin = null;
    originLabel = "";
    refreshMarkers();
    swapButton.disabled = true;
    invalidateRoute();
    const query = originInput.value.trim();
    if (query.length < MINIMUM_SEARCH_LENGTH) {
      clearOriginResults();
      status.textContent = query
        ? "Enter at least 2 characters to search."
        : "Choose your current location or search for a starting point.";
      return;
    }
    searchTimer = window.setTimeout(() => void searchOrigin(), 350);
  });
  find("[data-directions-close]").addEventListener("click", close);
  currentLocationButton.addEventListener("click", () => void useCurrentLocation());
  swapButton.addEventListener("click", swapRoutePoints);
  pickOriginButton.addEventListener("click", () => beginMapPicking("origin"));
  pickDestinationButton.addEventListener("click", () => beginMapPicking("destination"));
  map.on("click", handleMapClick);
  document.addEventListener("keydown", handleKeyDown);

  return {
    setDestination,
    close,
    get isPicking() { return pickingPoint !== null; },
    dispose() {
      close();
      map.off("click", handleMapClick);
      document.removeEventListener("keydown", handleKeyDown);
      panel.remove();
      if (map.getLayer(LAYER_ID)) map.removeLayer(LAYER_ID);
      if (map.getLayer(ALTERNATIVE_LAYER_ID)) map.removeLayer(ALTERNATIVE_LAYER_ID);
      if (map.getSource(SOURCE_ID)) map.removeSource(SOURCE_ID);
    },
  };
}
