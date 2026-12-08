// @vitest-environment jsdom
import { afterEach, describe, expect, test, vi } from "vitest";

vi.mock("../js/api/apiClient.js", () => ({
  apiClient: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn(),
    getBlob: vi.fn(),
  },
}));

import { mapService } from "../js/services/mapService.js";
import { mountDirectionsPlanner } from "../js/pages/directionsPlanner.js?v=20261208.1";

describe("safe route recommendation UI", () => {
  let planner;

  afterEach(() => {
    planner?.dispose();
    planner = null;
    Reflect.deleteProperty(navigator, "geolocation");
    vi.restoreAllMocks();
    document.body.replaceChildren();
  });

  function openPlanner(options) {
    document.body.innerHTML = '<main><div class="map-canvas-wrap"></div></main>';
    const source = { data: null, setData(data) { this.data = data; } };
    const layers = new Map();
    const mapHandlers = new Map();
    const map = {
      getSource: vi.fn(() => source.data ? source : null),
      addSource: vi.fn((_id, definition) => { source.data = definition.data; }),
      getLayer: vi.fn((id) => layers.get(id)),
      addLayer: vi.fn((layer) => layers.set(layer.id, layer)),
      removeLayer: vi.fn((id) => layers.delete(id)),
      removeSource: vi.fn(() => { source.data = null; }),
      fitBounds: vi.fn(),
      on: vi.fn((eventName, handler) => mapHandlers.set(eventName, handler)),
      off: vi.fn((eventName) => mapHandlers.delete(eventName)),
    };
    window.mapboxgl = {
      Marker: class {
        setLngLat() { return this; }
        addTo() { return this; }
        remove() {}
      },
      LngLatBounds: class {
        extend() { return this; }
      },
    };
    window.matchMedia = vi.fn(() => ({ matches: false }));
    planner = mountDirectionsPlanner(document.body, map, options);
    return { source, mapHandlers };
  }

  function mockGeolocation(getCurrentPosition) {
    Object.defineProperty(navigator, "geolocation", {
      configurable: true,
      value: { getCurrentPosition },
    });
  }

  test("shows alternatives and selects the recommended lower-risk route", async () => {
    const onOpen = vi.fn();
    const { source, mapHandlers } = openPlanner({ onOpen });
    vi.spyOn(mapService, "getSafeDirections").mockResolvedValue({
      recommendedRouteId: "route-2",
      recommendationReason: "This route lowers the estimated risk score by 40 points and adds about 2 minutes.",
      routes: [
        createCandidate("route-1", false, 600, 1000, 60, [[106, 10], [106.1, 10.1]]),
        createCandidate("route-2", true, 720, 1200, 20, [[106, 10], [106.05, 10.15], [106.1, 10.1]]),
      ],
    });

    planner.setDestination({ latitude: 10.1, longitude: 106.1 }, "Destination");
    expect(onOpen).toHaveBeenCalledOnce();
    document.querySelector("[data-directions-pick-origin]").click();
    expect(planner.isPicking).toBe(true);
    mapHandlers.get("click")({ lngLat: { latitude: 10, lat: 10, longitude: 106, lng: 106 } });

    await vi.waitFor(() => {
      expect(document.querySelectorAll("[data-route-id]")).toHaveLength(2);
    });
    expect(planner.isPicking).toBe(false);
    expect(document.querySelector("[data-directions-origin-input]").value)
      .toContain("Map point");
    expect(document.querySelector('[data-route-id="route-2"]').classList.contains("is-selected"))
      .toBe(true);
    expect(document.querySelector("[data-directions-recommendation]").textContent)
      .toContain("lowers the estimated risk score by 40 points");
    expect(document.querySelector("[data-directions-risk-score]").textContent).toBe("20/100");
    expect(source.data.features).toHaveLength(2);
    expect(source.data.features.find((feature) => feature.properties.routeId === "route-2")
      .properties.selected).toBe(true);
  });

  test("handles a nearby SOS without requesting a route and lets the user pick a different start", async () => {
    const { mapHandlers } = openPlanner();
    mockGeolocation((success) => success({ coords: { latitude: 10, longitude: 106, accuracy: 6 } }));
    const getDirections = vi.spyOn(mapService, "getSafeDirections").mockResolvedValue({
      recommendedRouteId: "route-1",
      routes: [createCandidate("route-1", true, 600, 1000, 20, [[106, 10.001], [106, 10.00004]])],
    });

    planner.setDestination({ latitude: 10.00004, longitude: 106 }, "SOS location", { useCurrentLocation: true });
    const status = document.querySelector("[data-directions-status]");
    await vi.waitFor(() => expect(status.textContent).toContain("less than 10 m"));
    expect(getDirections).not.toHaveBeenCalled();
    expect(document.querySelector("[data-directions-origin-input]").value).toContain("±6 m");

    document.querySelector("[data-directions-pick-origin]").click();
    mapHandlers.get("click")({ lngLat: { lat: 10.001, lng: 106 } });
    await vi.waitFor(() => expect(document.querySelector('[data-route-id="route-1"]')).not.toBeNull());
    expect(getDirections).toHaveBeenCalledOnce();
  });

  test("explains the uncertainty when a coarse estimate overlaps the SOS", async () => {
    openPlanner();
    const coords = { latitude: 10, longitude: 106, accuracy: 120 };
    const getCurrentPosition = vi.fn((success) => success({ coords }));
    mockGeolocation(getCurrentPosition);
    const getDirections = vi.spyOn(mapService, "getSafeDirections");

    planner.setDestination({ latitude: 10, longitude: 106 }, "SOS location", { useCurrentLocation: true });
    await vi.waitFor(() => {
      expect(document.querySelector("[data-directions-status]").textContent).toContain("estimated location overlaps");
    });
    expect(getCurrentPosition).toHaveBeenCalledTimes(2);
    expect(getDirections).not.toHaveBeenCalled();
  });

  test("a pending location lookup cannot replace a starting point the user is typing", async () => {
    openPlanner();
    let finishLocation;
    mockGeolocation((success) => { finishLocation = success; });
    const getDirections = vi.spyOn(mapService, "getSafeDirections");

    planner.setDestination({ latitude: 10.1, longitude: 106.1 }, "SOS location", { useCurrentLocation: true });
    const input = document.querySelector("[data-directions-origin-input]");
    input.value = "My chosen address";
    input.dispatchEvent(new Event("input"));
    finishLocation({ coords: { latitude: 10, longitude: 106, accuracy: 5 } });
    await new Promise((resolve) => setTimeout(resolve, 0));

    expect(input.value).toBe("My chosen address");
    expect(document.querySelector("[data-directions-current]").disabled).toBe(false);
    expect(getDirections).not.toHaveBeenCalled();
  });
});

function createCandidate(routeId, isRecommended, duration, distance, riskScore, coordinates) {
  return {
    routeId,
    isRecommended,
    additionalDurationSeconds: Math.max(0, duration - 600),
    additionalDistanceMeters: Math.max(0, distance - 1000),
    route: {
      durationSeconds: duration,
      distanceMeters: distance,
      estimatedArrivalAt: new Date(Date.now() + duration * 1000).toISOString(),
      geometry: { type: "LineString", coordinates },
      steps: [],
    },
    riskAssessment: {
      riskScore,
      riskLevel: riskScore >= 40 ? "high" : "medium",
      warnings: [],
    },
  };
}
