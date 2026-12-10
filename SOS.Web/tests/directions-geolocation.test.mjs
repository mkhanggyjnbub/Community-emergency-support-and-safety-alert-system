import { describe, expect, test, vi } from "vitest";
import { resolveCurrentPosition } from "../js/pages/directionsPlanner.js?v=20261208.1";

describe("resolveCurrentPosition", () => {
  test("uses desktop-friendly positioning first", async () => {
    const position = { coords: { latitude: 10.03, longitude: 105.78 } };
    const getCurrentPosition = vi.fn((success) => success(position));

    await expect(resolveCurrentPosition({ getCurrentPosition })).resolves.toBe(position);
    expect(getCurrentPosition).toHaveBeenCalledOnce();
    expect(getCurrentPosition.mock.calls[0][2]).toEqual({
      enableHighAccuracy: false,
      timeout: 15_000,
      maximumAge: 60_000,
    });
  });

  test("retries with high accuracy after a position-unavailable error", async () => {
    const position = { coords: { latitude: 10.03, longitude: 105.78 } };
    const getCurrentPosition = vi.fn()
      .mockImplementationOnce((_success, failure) => failure({ code: 2 }))
      .mockImplementationOnce((success) => success(position));

    await expect(resolveCurrentPosition({ getCurrentPosition })).resolves.toBe(position);
    expect(getCurrentPosition).toHaveBeenCalledTimes(2);
    expect(getCurrentPosition.mock.calls[1][2]).toEqual({
      enableHighAccuracy: true,
      timeout: 20_000,
      maximumAge: 0,
    });
  });

  test("does not retry after permission is denied", async () => {
    const denied = { code: 1 };
    const getCurrentPosition = vi.fn((_success, failure) => failure(denied));

    await expect(resolveCurrentPosition({ getCurrentPosition })).rejects.toBe(denied);
    expect(getCurrentPosition).toHaveBeenCalledOnce();
  });

  test("requests a fresh precise position when the estimated position overlaps the SOS destination", async () => {
    const estimated = { coords: { latitude: 10, longitude: 106, accuracy: 2000 } };
    const precise = { coords: { latitude: 10, longitude: 106, accuracy: 15 } };
    const getCurrentPosition = vi.fn()
      .mockImplementationOnce((success) => success(estimated))
      .mockImplementationOnce((success) => success(precise));

    await expect(resolveCurrentPosition(
      { getCurrentPosition },
      { destination: { latitude: 10.01, longitude: 106 } },
    )).resolves.toBe(precise);
    expect(getCurrentPosition).toHaveBeenCalledTimes(2);
    expect(getCurrentPosition.mock.calls[1][2]).toEqual({
      enableHighAccuracy: true,
      timeout: 20_000,
      maximumAge: 0,
    });
  });

  test("does not route from a position whose accuracy still overlaps the destination", async () => {
    const position = { coords: { latitude: 10, longitude: 106, accuracy: 2000 } };
    const getCurrentPosition = vi.fn((success) => success(position));

    await expect(resolveCurrentPosition(
      { getCurrentPosition },
      { destination: { latitude: 10.01, longitude: 106 } },
    )).rejects.toMatchObject({ code: "LOCATION_OVERLAP" });
    expect(getCurrentPosition).toHaveBeenCalledTimes(2);
  });
});

describe("positioning for directions", () => {
  test("starts with a fresh high-accuracy fix", async () => {
    const position = { coords: { latitude: 10.03, longitude: 105.78, accuracy: 8 } };
    const getCurrentPosition = vi.fn((success) => success(position));

    await expect(resolveCurrentPosition({ getCurrentPosition }, { forDirections: true })).resolves.toBe(position);
    expect(getCurrentPosition).toHaveBeenCalledOnce();
    expect(getCurrentPosition.mock.calls[0][2]).toEqual({
      enableHighAccuracy: true,
      timeout: 12_000,
      maximumAge: 0,
    });
  });

  test.each([12, 120])("keeps the most accurate fix after a coarse reading (second accuracy %i m)", async (accuracy) => {
    const first = { coords: { latitude: 10.03, longitude: 105.78, accuracy: 90 } };
    const second = { coords: { latitude: 10.04, longitude: 105.79, accuracy } };
    const getCurrentPosition = vi.fn()
      .mockImplementationOnce((success) => success(first))
      .mockImplementationOnce((success) => success(second));

    await expect(resolveCurrentPosition({ getCurrentPosition }, { forDirections: true }))
      .resolves.toBe(accuracy < first.coords.accuracy ? second : first);
    expect(getCurrentPosition.mock.calls[1][2]).toEqual({
      enableHighAccuracy: true,
      timeout: 5_000,
      maximumAge: 0,
    });
  });

  test("falls back to a fresh standard reading on devices without a high-accuracy fix", async () => {
    const position = { coords: { latitude: 10.03, longitude: 105.78, accuracy: 80 } };
    const getCurrentPosition = vi.fn()
      .mockImplementationOnce((_success, failure) => failure({ code: 3 }))
      .mockImplementationOnce((success) => success(position));

    await expect(resolveCurrentPosition({ getCurrentPosition }, { forDirections: true })).resolves.toBe(position);
    expect(getCurrentPosition.mock.calls[1][2]).toEqual({
      enableHighAccuracy: false,
      timeout: 8_000,
      maximumAge: 0,
    });
  });

  test("refines a fix that meets the accuracy target but still overlaps the destination", async () => {
    const first = { coords: { latitude: 10, longitude: 106, accuracy: 25 } };
    const refined = { coords: { latitude: 10, longitude: 106, accuracy: 5 } };
    const getCurrentPosition = vi.fn()
      .mockImplementationOnce((success) => success(first))
      .mockImplementationOnce((success) => success(refined));

    await expect(resolveCurrentPosition({ getCurrentPosition }, {
      forDirections: true,
      destination: { latitude: 10.00015, longitude: 106 },
    })).resolves.toBe(refined);
    expect(getCurrentPosition).toHaveBeenCalledTimes(2);
  });

  test.each(["fallback", "refinement"])("rejects an overlapping fix after %s fails", async (mode) => {
    const position = { coords: { latitude: 10, longitude: 106, accuracy: 120 } };
    const succeed = (success) => success(position);
    const fail = (_success, failure) => failure({ code: 3 });
    const getCurrentPosition = vi.fn()
      .mockImplementationOnce(mode === "fallback" ? fail : succeed)
      .mockImplementationOnce(mode === "fallback" ? succeed : fail);

    await expect(resolveCurrentPosition({ getCurrentPosition }, {
      forDirections: true,
      destination: { latitude: 10, longitude: 106 },
    })).rejects.toMatchObject({ code: "LOCATION_OVERLAP" });
    expect(getCurrentPosition).toHaveBeenCalledTimes(2);
  });
});
