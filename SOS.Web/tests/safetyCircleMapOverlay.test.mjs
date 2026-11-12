// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from "vitest";
vi.mock("../js/services/safetyCircleService.js", () => ({ safetyCircleService: {
  getOverview: vi.fn(), getMemberships: vi.fn(), getLiveLocations: vi.fn(),
} }));
vi.mock("../js/services/mapService.js?v=20261104.3", () => ({ mapService: { reverseGeocode: vi.fn() } }));
import { safetyCircleService } from "../js/services/safetyCircleService.js";
import { mapService } from "../js/services/mapService.js?v=20261104.3";
import { mountSafetyCircleMapOverlay } from "../js/pages/safetyCircleMapOverlay.js";

let overlay;
let popups;
let sample;
let options;
let root;

beforeEach(async () => {
  vi.useFakeTimers();
  vi.setSystemTime(new Date("2026-11-12T12:00:00Z"));
  document.documentElement.dataset.sosRealtimeState = "connected";
  document.body.innerHTML = '<main><p data-circle-overlay-status></p><div data-circle-indicators></div></main>';
  root = document.querySelector("main");
  sessionStorage.setItem("sos:safety-circle-map-circles", JSON.stringify({ userId: "viewer", circleIds: ["circle"] }));
  sample = { circleId: "circle", userId: "member", displayName: "Member", latitude: 10, longitude: 106,
    accuracy: 5, speed: 3, capturedAt: new Date().toISOString(),
    freshUntil: new Date(Date.now() + 30_000).toISOString(), expiresAt: new Date(Date.now() + 60_000).toISOString(),
    device: { capturedAt: new Date().toISOString(), batteryPercentage: 65, isCharging: true,
      networkType: "wifi", wifiSsidConsent: true, wifiSsidStatus: "available", wifiSsid: '<img src=x onerror="alert(1)">' },
  };
  safetyCircleService.getOverview.mockResolvedValue({ circleId: "circle", owner: { userId: "viewer", fullName: "Viewer" } });
  safetyCircleService.getMemberships.mockResolvedValue([]);
  safetyCircleService.getLiveLocations.mockResolvedValue([sample]);
  mapService.reverseGeocode.mockResolvedValue("Test address");
  popups = [];
  window.mapboxgl = {
    Popup: class {
      constructor() { this.open = false; popups.push(this); }
      setMaxWidth() { return this; }
      setDOMContent(element) { this.element = element; return this; }
      on(_name, handler) { this.onOpen = handler; return this; }
      isOpen() { return this.open; }
      show() { this.open = true; root.append(this.element); this.onOpen(); }
      remove() { this.open = false; this.element.remove(); }
    },
    Marker: class {
      constructor({ element }) { this.element = element; }
      setLngLat() { return this; }
      setPopup(popup) { this.popup = popup; return this; }
      addTo() { root.append(this.element); return this; }
      remove() { this.element.remove(); this.popup.remove(); }
    },
  };
  options = { getDistance: () => 100, distanceBetween: () => 0 };
  overlay = mountSafetyCircleMapOverlay(root, {
    getCanvas: () => ({ clientWidth: 900, clientHeight: 600 }), project: () => ({ x: 100, y: 100 }), on: vi.fn(), off: vi.fn(),
  }, "viewer", "test-token", options);
  await vi.advanceTimersByTimeAsync(0);
});

afterEach(() => {
  overlay.dispose();
  vi.useRealTimers();
  vi.clearAllMocks();
  document.body.replaceChildren();
  sessionStorage.clear();
});

test("popup renders only the requested device and location data", async () => {
  popups[0].show();
  expect(root.querySelector("[data-popup-battery]").textContent).toBe("65%");
  expect(root.querySelector("[data-popup-accuracy]").textContent).toBe("±5 m");
  expect(root.querySelector("[data-popup-distance]").textContent).toBe("100 m");
  expect(root.querySelector("[data-popup-charging]")).toBeNull();
  expect(root.querySelector("[data-popup-network]")).toBeNull();
  expect(root.querySelector("[data-popup-wifi]")).toBeNull();
  expect(root.querySelector("[data-popup-speed]")).toBeNull();
  expect(root.querySelector("[data-popup-sos]")).toBeNull();
  expect(root.querySelector("[data-popup-directions]")).toBeNull();
  document.dispatchEvent(new CustomEvent("sos:location-updated", { detail: { ...sample, latitude: 10.02 } }));
  document.dispatchEvent(new CustomEvent("sos:location-stopped", { detail: sample }));
  expect(root.querySelector(".map-circle-marker")).toBeNull();
});

test("disconnect hides fresh device readings", () => {
  popups[0].show();
  document.dispatchEvent(new Event("sos:realtime-disconnected"));
  expect(root.querySelector("[data-popup-battery]").textContent).toBe("Unavailable");
  expect(root.querySelector("[data-popup-warning]").hidden).toBe(false);
});

test("geocoding is cached and expiry removes the popup", async () => {
  popups[0].show();
  await vi.advanceTimersByTimeAsync(300);
  expect(mapService.reverseGeocode).toHaveBeenCalledTimes(1);
  document.dispatchEvent(new CustomEvent("sos:location-updated", { detail: { ...sample, latitude: 10.00001 } }));
  await vi.advanceTimersByTimeAsync(1000);
  expect(mapService.reverseGeocode).toHaveBeenCalledTimes(1);
  await vi.advanceTimersByTimeAsync(60_000);
  expect(root.querySelector(".map-circle-marker")).toBeNull();
});

test("access revocation closes immediately and a pending snapshot cannot restore it", async () => {
  popups[0].show();
  let complete;
  safetyCircleService.getLiveLocations.mockReturnValueOnce(new Promise((resolve) => { complete = resolve; }));
  document.dispatchEvent(new Event("sos:location-sync"));
  document.dispatchEvent(new CustomEvent("sos:location-access-revoked", { detail: { circleId: "circle" } }));
  expect(root.querySelector(".map-circle-marker")).toBeNull();
  complete([sample]);
  await vi.advanceTimersByTimeAsync(0);
  expect(root.querySelector(".map-circle-marker")).toBeNull();
});
