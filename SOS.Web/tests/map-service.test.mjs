import { afterEach, describe, expect, test, vi } from "vitest";
import { mapApi } from "../js/api/mapApi.js?v=20261111.3";
import { mapService } from "../js/services/mapService.js";

describe("UT092 mapService.searchPlaces", () => {
  afterEach(() => vi.restoreAllMocks());

  test("UT092-01 trims a non-empty query and returns the API places", async () => {
    const places = [{ refId: "place-1", name: "Central Hospital" }];
    const search = vi.spyOn(mapApi, "searchPlaces").mockResolvedValue(places);

    await expect(mapService.searchPlaces("  Central Hospital  ")).resolves.toEqual(places);
    expect(search).toHaveBeenCalledOnce();
    expect(search).toHaveBeenCalledWith("Central Hospital");
  });

  test("UT092-02 skips the API for a whitespace-only query", async () => {
    const search = vi.spyOn(mapApi, "searchPlaces");

    await expect(mapService.searchPlaces(" \t ")).resolves.toEqual([]);
    expect(search).not.toHaveBeenCalled();
  });

  test("UT092-03 normalizes a non-array API payload to an empty list", async () => {
    vi.spyOn(mapApi, "searchPlaces").mockResolvedValue({ items: [] });

    await expect(mapService.searchPlaces("hospital")).resolves.toEqual([]);
  });

  test("UT092-04 propagates an API failure without replacing it", async () => {
    const failure = Object.assign(new Error("Map service unavailable."), { status: 503 });
    vi.spyOn(mapApi, "searchPlaces").mockRejectedValue(failure);

    await expect(mapService.searchPlaces("hospital")).rejects.toBe(failure);
  });

  test("UT092-05 rejects a null query before calling the API", async () => {
    const search = vi.spyOn(mapApi, "searchPlaces");

    await expect(mapService.searchPlaces(null)).rejects.toBeInstanceOf(TypeError);
    expect(search).not.toHaveBeenCalled();
  });
});

describe("mapService.getDirections", () => {
  afterEach(() => vi.restoreAllMocks());

  test("forwards normalized coordinates to the map API", async () => {
    const route = { distanceMeters: 1200, durationSeconds: 300 };
    const request = vi.spyOn(mapApi, "getDirections").mockResolvedValue(route);

    await expect(mapService.getDirections(
      { latitude: "10.1", longitude: "106.1" },
      { latitude: 10.2, longitude: 106.2 },
    )).resolves.toBe(route);
    expect(request).toHaveBeenCalledWith({
      originLatitude: 10.1,
      originLongitude: 106.1,
      destinationLatitude: 10.2,
      destinationLongitude: 106.2,
      profile: "driving",
    });
  });

  test("rejects invalid coordinates before calling the API", () => {
    const request = vi.spyOn(mapApi, "getDirections");
    expect(() => mapService.getDirections(
      { latitude: 100, longitude: 106.1 },
      { latitude: 10.2, longitude: 106.2 },
    )).toThrow(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});

describe("mapService.reverseGeocode", () => {
  afterEach(() => vi.restoreAllMocks());

  test("uses the feature API and returns its address", async () => {
    const request = vi.spyOn(mapApi, "reverseGeocode")
      .mockResolvedValue({ address: "Can Tho, Vietnam" });
    const controller = new AbortController();

    await expect(mapService.reverseGeocode(10.03, 105.78, controller.signal))
      .resolves.toBe("Can Tho, Vietnam");
    expect(request).toHaveBeenCalledWith(10.03, 105.78, {
      signal: controller.signal,
    });
  });

  test("rejects invalid coordinates before calling the API", async () => {
    const request = vi.spyOn(mapApi, "reverseGeocode");

    await expect(mapService.reverseGeocode(91, 105.78)).rejects.toBeInstanceOf(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});

describe("mapService.loadMapAiAnalysis", () => {
  afterEach(() => vi.restoreAllMocks());

  test("loads an AI moderation result for a supported map target", async () => {
    const analysis = { status: "completed", recommendation: "review" };
    const request = vi.spyOn(mapApi, "getMapAiAnalysis").mockResolvedValue(analysis);

    await expect(mapService.loadMapAiAnalysis("checkpoint", "checkpoint-1"))
      .resolves.toBe(analysis);
    expect(request).toHaveBeenCalledWith("checkpoint", "checkpoint-1");
  });

  test("rejects unsupported targets without calling the API", () => {
    const request = vi.spyOn(mapApi, "getMapAiAnalysis");

    expect(() => mapService.loadMapAiAnalysis("danger_zone", "zone-1")).toThrow(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});

describe("mapService.getSafeDirections", () => {
  afterEach(() => vi.restoreAllMocks());

  test("forwards normalized coordinates to the safe directions API", async () => {
    const response = {
      recommendedRouteId: "route-1",
      recommendationReason: "One route was available.",
      routes: [{
        routeId: "route-1",
        route: { distanceMeters: 1200, durationSeconds: 300 },
        riskAssessment: { riskScore: 8, riskLevel: "low", warnings: [] },
      }],
    };
    const request = vi.spyOn(mapApi, "getSafeDirections").mockResolvedValue(response);

    await expect(mapService.getSafeDirections(
      { latitude: "10.1", longitude: "106.1" },
      { latitude: 10.2, longitude: 106.2 },
    )).resolves.toBe(response);
    expect(request).toHaveBeenCalledWith({
      originLatitude: 10.1,
      originLongitude: 106.1,
      destinationLatitude: 10.2,
      destinationLongitude: 106.2,
      profile: "driving",
    });
  });

  test("rejects invalid coordinates before calling the safe directions API", () => {
    const request = vi.spyOn(mapApi, "getSafeDirections");
    expect(() => mapService.getSafeDirections(
      { latitude: 10.1, longitude: 206.1 },
      { latitude: 10.2, longitude: 106.2 },
    )).toThrow(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});
