import { describe, expect, test, vi } from "vitest";
import { resolveCurrentPosition } from "../js/pages/directionsPlanner.js?v=20261111.1";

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
      { latitude: 10.01, longitude: 106 },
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
      { latitude: 10.01, longitude: 106 },
    )).rejects.toMatchObject({ code: "LOCATION_OVERLAP" });
    expect(getCurrentPosition).toHaveBeenCalledTimes(2);
  });
});
