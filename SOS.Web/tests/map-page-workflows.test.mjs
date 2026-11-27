// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { afterEach, beforeEach, expect, test, vi } from "vitest";

import { mountMap } from "../js/pages/mapPage.js";
import { mapService } from "../js/services/mapService.js?v=20261111.3";

vi.mock("../js/services/mapService.js?v=20261111.3", () => ({
  mapService: {
    loadConfiguration: vi.fn(),
    loadCheckpoints: vi.fn(),
    loadManagedCheckpoints: vi.fn(),
    saveCheckpoint: vi.fn(),
    loadDangerousRoutes: vi.fn(),
    loadManagedDangerousRoutes: vi.fn(),
    loadDangerZones: vi.fn(),
    searchPlaces: vi.fn(),
    loadPlaceDetail: vi.fn(),
  },
}));
vi.mock("../js/components/mapComments.js?v=20261101.2", () => ({
  createMapComments: () => document.createElement("section"),
}));

class MapSdk {
  constructor({ container }) {
    this.container = container;
    this.sources = new Map();
    this.layers = new Map();
    MapSdk.current = this;
  }

  on = vi.fn();
  off = vi.fn();
  flyTo = vi.fn();
  easeTo = vi.fn();
  remove = vi.fn();
  loaded = () => true;
  addControl = vi.fn();
  setLanguage = vi.fn();
  setWorldview = vi.fn();
  getCanvas = () => this.container;
  getZoom = () => 13;
  getCenter = () => ({ lng: 106.69, lat: 10.77 });

  addSource(id, { data }) {
    const source = { data, setData(next) { this.data = next; } };
    this.sources.set(id, source);
  }

  getSource(id) { return this.sources.get(id); }
  addLayer(layer) { this.layers.set(layer.id, layer); }
  getLayer(id) { return this.layers.get(id); }
  removeLayer(id) { this.layers.delete(id); }
  removeSource(id) { this.sources.delete(id); }
}

class Marker {
  constructor({ element }) {
    this.element = element ?? document.createElement("span");
  }

  setLngLat() { return this; }
  addTo(map) { map.container.append(this.element); return this; }
  remove() { this.element.remove(); }
}

const route = {
  routeId: "route-1",
  status: "approved",
  riskLevel: "high",
  startLatitude: 10.77,
  startLongitude: 106.69,
  endLatitude: 10.78,
  endLongitude: 106.70,
};
const checkpoint = {
  checkpointId: "checkpoint-1",
  checkpointName: "Public river checkpoint",
  status: "approved",
  riskLevel: "high",
  latitude: 10.77,
  longitude: 106.69,
};
const place = {
  refId: "station-1",
  name: "Community station",
  display: "Community station, District 1",
  latitude: 10.78,
  longitude: 106.70,
};
const page = readFileSync("pages/map/map.html", "utf8");
let root;

beforeEach(() => {
  vi.resetAllMocks();
  document.body.innerHTML = new DOMParser().parseFromString(page, "text/html").body.innerHTML;
  root = document.querySelector("main");
  vi.stubGlobal("matchMedia", () => ({ matches: false }));
  window.mapboxgl = {
    Map: MapSdk,
    Marker,
    NavigationControl: class {},
    GeolocateControl: class {
      on() {}
      trigger() {}
    },
  };
  mapService.loadConfiguration.mockResolvedValue({
    isConfigured: true,
    apiKey: "map-fixture",
    styleUrl: "mapbox://styles/fixture",
  });
  mapService.loadCheckpoints.mockResolvedValue([checkpoint]);
  mapService.loadDangerousRoutes.mockResolvedValue([route]);
});

afterEach(() => {
  window.dispatchEvent(new Event("pagehide"));
  delete window.mapboxgl;
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

test("guest map renders public layers and refetches confirmed changes once", async () => {
  await mountMap(root, null);
  expect(root.querySelector("[data-map-error]").hidden).toBe(true);
  expect(root.querySelector("[aria-label='View checkpoint Public river checkpoint']")).not.toBeNull();
  const map = MapSdk.current;
  const lines = map.getSource("dangerous-routes").data.features;
  expect(lines[0].geometry.coordinates).toEqual([[106.69, 10.77], [106.70, 10.78]]);
  expect(map.setLanguage).toHaveBeenCalled();
  expect(map.setWorldview).toHaveBeenCalled();

  mapService.loadCheckpoints.mockResolvedValue([]);
  document.dispatchEvent(new Event("sos:checkpoint-changed"));
  await vi.waitFor(() => expect(root.querySelector(".checkpoint-marker")).toBeNull());
  expect(mapService.loadCheckpoints).toHaveBeenCalledTimes(2);

  mapService.loadDangerousRoutes.mockResolvedValue([]);
  document.dispatchEvent(new Event("sos:dangerous-route-changed"));
  await vi.waitFor(() => expect(map.getSource("dangerous-routes").data.features).toEqual([]));
  expect(mapService.loadDangerousRoutes).toHaveBeenCalledTimes(2);

  window.dispatchEvent(new Event("pagehide"));
  document.dispatchEvent(new Event("sos:checkpoint-changed"));
  expect(mapService.loadCheckpoints).toHaveBeenCalledTimes(2);
  expect(map.remove).toHaveBeenCalledOnce();
});

test("map search validates the inputs and opens the selected place", async () => {
  mapService.searchPlaces.mockResolvedValue([place]);
  mapService.loadPlaceDetail.mockResolvedValue(place);
  await mountMap(root, null);
  const form = root.querySelector("[data-map-search-form]");
  const input = root.querySelector("[data-map-search-input]");
  const status = root.querySelector("[data-map-search-status]");

  input.value = " a ";
  form.dispatchEvent(new Event("submit", { cancelable: true }));
  expect(status.textContent).toContain("at least 2");
  expect(mapService.searchPlaces).not.toHaveBeenCalled();

  input.value = "  station  ";
  form.dispatchEvent(new Event("submit", { cancelable: true }));
  await vi.waitFor(() => expect(status.textContent).toBe("1 place found."));
  expect(mapService.searchPlaces).toHaveBeenCalledWith("station");
  root.querySelector(".map-search-result").click();
  await vi.waitFor(() => expect(status.textContent).toBe("Location selected."));
  expect(mapService.loadPlaceDetail).toHaveBeenCalledWith("station-1");
  expect(root.querySelector("[data-map-detail-content]").textContent).toContain(place.name);
  expect(MapSdk.current.flyTo).toHaveBeenCalledWith(expect.objectContaining({
    center: [106.70, 10.78],
  }));

  root.querySelector("[data-map-clear-search]").click();
  expect(input.value).toBe("");
  expect(root.querySelector("[data-map-search-results]").hidden).toBe(true);
});

test("map initialization surfaces missing configuration and a retry control", async () => {
  mapService.loadConfiguration.mockResolvedValue({ isConfigured: false });
  vi.spyOn(console, "error").mockImplementation(() => {});
  await mountMap(root, null);
  expect(root.querySelector("[data-map-error]").textContent).toContain("not configured");
  expect(root.querySelector("[data-map-retry]").hidden).toBe(false);
  expect(root.querySelector("[data-map-loading]").hidden).toBe(true);
  expect(mapService.loadCheckpoints).not.toHaveBeenCalled();
});

test("Map Moderator can update a checkpoint and see the stored record after refresh", async () => {
  const updated = { ...checkpoint, checkpointName: "Updated north checkpoint", riskLevel: "medium" };
  mapService.loadManagedCheckpoints.mockResolvedValueOnce([checkpoint]).mockResolvedValue([updated]);
  mapService.loadManagedDangerousRoutes.mockResolvedValue([route]);
  mapService.loadDangerZones.mockResolvedValue([{
    zoneId: "zone-1", zoneName: "Flood zone", riskLevel: "high",
    boundary: [
      { latitude: 10.7, longitude: 106.7 },
      { latitude: 10.8, longitude: 106.7 },
      { latitude: 10.8, longitude: 106.8 },
      { latitude: 10.7, longitude: 106.7 },
    ],
  }]);
  mapService.saveCheckpoint.mockResolvedValue(updated);
  await mountMap(root, { role: "MapModerator" });
  expect(root.querySelector("[data-map-error]").hidden).toBe(true);
  expect(mapService.loadDangerZones).toHaveBeenCalledWith(true);
  expect(MapSdk.current.getSource("danger-zones").data.features[0].properties.zoneId).toBe("zone-1");

  root.querySelector(".checkpoint-marker").click();
  const details = root.querySelector("[data-map-detail-content]");
  const edit = Array.from(details.querySelectorAll("button"))
    .find(button => button.textContent === "Edit checkpoint");
  expect(edit).toBeDefined();
  edit.click();
  const form = root.querySelector("[data-checkpoint-form]");
  expect(form.elements.checkpointId.value).toBe(checkpoint.checkpointId);
  form.elements.checkpointName.value = `  ${updated.checkpointName}  `;
  form.elements.riskLevel.value = "medium";
  form.dispatchEvent(new Event("submit", { cancelable: true }));
  await vi.waitFor(() => expect(root.querySelector(".checkpoint-marker").title)
    .toBe(updated.checkpointName));
  const [id, body] = mapService.saveCheckpoint.mock.calls[0];
  expect(id).toBe(checkpoint.checkpointId);
  expect(body.get("checkpointName")).toBe(updated.checkpointName);
  expect(body.get("riskLevel")).toBe("medium");
  expect(mapService.loadManagedCheckpoints).toHaveBeenCalledTimes(2);
});
