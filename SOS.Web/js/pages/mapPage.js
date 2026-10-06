import { mapService } from "../services/mapService.js";
import { mountSafetyCircleMapOverlay } from "./safetyCircleMapOverlay.js";

const DEFAULT_CENTER = Object.freeze([109.8, 14.0]);
const DEFAULT_ZOOM = 5;
const LOCATION_ZOOM = 16;
const DEFAULT_SDK_VERSION = "3.30.0";
const MAP_LANGUAGE = "vi";
const MAP_WORLDVIEW = "VN";
const VIETNAM_MARITIME_LABELS_SOURCE = "vietnam-maritime-labels";
const VIETNAM_ARCHIPELAGO_LABELS_LAYER = "vietnam-archipelago-labels";
const VIETNAM_ISLAND_POINTS_LAYER = "vietnam-island-points";
const VIETNAM_ISLAND_LABELS_LAYER = "vietnam-island-labels";
const EAST_SEA_LABEL_LAYER = "east-sea-label";
const VIETNAM_MARITIME_LABELS = Object.freeze({
  type: "FeatureCollection",
  features: [
    {
      type: "Feature",
      properties: {
        label: "Quần đảo Hoàng Sa (Việt Nam)",
        kind: "archipelago",
      },
      // Anchor the overview label on an actual island so wheel-zoom stays on land.
      geometry: { type: "Point", coordinates: [111.617, 16.54] },
    },
    {
      type: "Feature",
      properties: {
        label: "Quần đảo Trường Sa (Việt Nam)",
        kind: "archipelago",
      },
      // Nam Yết is used as the overview anchor for the dispersed archipelago.
      geometry: { type: "Point", coordinates: [114.367, 10.183] },
    },
    {
      type: "Feature",
      properties: { label: "BIỂN ĐÔNG", kind: "sea" },
      geometry: { type: "Point", coordinates: [113.3, 13.5] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Hoàng Sa", kind: "island", group: "Hoàng Sa" },
      geometry: { type: "Point", coordinates: [111.617, 16.54] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Phú Lâm", kind: "island", group: "Hoàng Sa" },
      geometry: { type: "Point", coordinates: [112.339, 16.833] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Linh Côn", kind: "island", group: "Hoàng Sa" },
      geometry: { type: "Point", coordinates: [112.733, 16.667] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Tri Tôn", kind: "island", group: "Hoàng Sa" },
      geometry: { type: "Point", coordinates: [111.2, 15.783] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Song Tử Tây", kind: "island", group: "Trường Sa" },
      geometry: { type: "Point", coordinates: [114.329, 11.429] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Sơn Ca", kind: "island", group: "Trường Sa" },
      geometry: { type: "Point", coordinates: [114.478, 10.375] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Nam Yết", kind: "island", group: "Trường Sa" },
      geometry: { type: "Point", coordinates: [114.367, 10.183] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Sinh Tồn", kind: "island", group: "Trường Sa" },
      geometry: { type: "Point", coordinates: [114.33, 9.88] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo Trường Sa", kind: "island", group: "Trường Sa" },
      geometry: { type: "Point", coordinates: [111.917, 8.644] },
    },
    {
      type: "Feature",
      properties: { label: "Đảo An Bang", kind: "island", group: "Trường Sa" },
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
    const map = createMap(elements.canvas, configuration);
    await waitForMapLoad(map);
    applyVietnamLocalization(map);
    addVietnamMaritimeLabels(map);

    const state = {
      map,
      selectedMarker: null,
      selectedPopup: null,
      selectedRefId: null,
    };
    bindSearch(elements, state);
    if (["Customer", "Supporter"].includes(session?.role)) {
      mountSafetyCircleMapOverlay(root, map, session.userId);
    }
  } catch (error) {
    console.error("Failed to initialize Mapbox.", error);
    showMapError(elements, error.message || "Unable to initialize Mapbox.");
    elements.retryButton.addEventListener("click", () => window.location.reload(), { once: true });
  } finally {
    setLoading(elements, false);
  }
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
  };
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

function createMap(canvas, configuration) {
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
  return map;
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

    showPlaceOnMap(state, detail, place);
    elements.searchResults.hidden = true;
    elements.searchStatus.textContent = "Location selected.";
  } catch (error) {
    console.error("Place detail failed.", error);
    if (state.selectedRefId === place.refId) {
      elements.searchStatus.textContent = "Unable to load this location's details.";
    }
  }
}

function showPlaceOnMap(state, detail, suggestion) {
  state.selectedPopup?.remove();
  state.selectedMarker?.remove();
  const coordinate = [Number(detail.longitude), Number(detail.latitude)];
  const popup = new window.mapboxgl.Popup({
    offset: 30,
    closeButton: true,
    closeOnClick: false,
    focusAfterOpen: true,
  }).setDOMContent(createLocationPopup(detail, suggestion));
  const marker = new window.mapboxgl.Marker({ color: "#8a2d1d" })
    .setLngLat(coordinate)
    .setPopup(popup)
    .addTo(state.map);
  state.selectedMarker = marker;
  state.selectedPopup = popup;
  state.map.flyTo({
    center: coordinate,
    zoom: LOCATION_ZOOM,
    essential: true,
    padding: { top: 120 },
  });
  marker.togglePopup();
}

function createLocationPopup(detail, suggestion) {
  const article = document.createElement("article");
  article.className = "map-location-popup";

  const title = document.createElement("h2");
  title.className = "map-location-popup__title";
  title.textContent = detail.name || suggestion.name || "Selected location";

  const address = document.createElement("p");
  address.className = "map-location-popup__address";
  address.textContent = detail.display || detail.address || suggestion.display || "";

  const details = document.createElement("dl");
  details.className = "map-location-popup__details";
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
      const label = document.createElement("dt");
      label.textContent = labelText;
      const value = document.createElement("dd");
      value.textContent = valueText;
      details.append(label, value);
    });

  article.append(title);
  if (address.textContent) article.append(address);
  article.append(details);
  return article;
}

function clearSelection(elements, state) {
  elements.searchInput.value = "";
  elements.searchStatus.textContent = "";
  elements.searchResults.replaceChildren();
  elements.searchResults.hidden = true;
  elements.clearSearchButton.hidden = true;
  state.selectedRefId = null;
  state.selectedPopup?.remove();
  state.selectedPopup = null;
  state.selectedMarker?.remove();
  state.selectedMarker = null;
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
