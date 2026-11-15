import { profileService } from "./profileService.js";

const LOCATION_REFRESH_MS = 3 * 60 * 1000;
const LOCATION_HEARTBEAT_MS = 2 * 60 * 1000;

function locationError(error) {
  if (error?.code === 1) {
    return new Error("Location permission was denied. Allow location access to receive nearby SOS requests.");
  }
  if (error?.code === 3) {
    return new Error("Your location request timed out. Check GPS and try again.");
  }
  return new Error("Your location could not be determined. Check GPS and try again.");
}

function sampleFrom(position, capturedAt) {
  return {
    latitude: position.coords.latitude,
    longitude: position.coords.longitude,
    capturedAt: new Date(capturedAt).toISOString(),
  };
}

export function createSupportAvailabilityService({
  profiles = profileService,
  geolocation = globalThis.navigator?.geolocation,
  now = () => Date.now(),
  setIntervalFn = globalThis.setInterval,
  clearIntervalFn = globalThis.clearInterval,
} = {}) {
  let watchId = null;
  let heartbeatId = null;
  let lastSentAt = 0;
  let locationUpdate = null;
  let onLocationError = () => {};

  function stopWatch() {
    if (watchId !== null && geolocation) geolocation.clearWatch(watchId);
    if (heartbeatId !== null) clearIntervalFn(heartbeatId);
    watchId = null;
    heartbeatId = null;
    lastSentAt = 0;
  }

  async function sendLocation(position, force = false, capturedAtOverride = null) {
    const capturedAt = capturedAtOverride ?? position.timestamp ?? now();
    if (!force && capturedAt - lastSentAt < LOCATION_REFRESH_MS) return;
    if (locationUpdate) return locationUpdate;
    const pending = profiles.updateSupportLocation(sampleFrom(position, capturedAt));
    locationUpdate = pending;
    try {
      await pending;
      lastSentAt = capturedAt;
    } finally {
      if (locationUpdate === pending) locationUpdate = null;
    }
  }

  async function refreshCurrentLocation() {
    const position = await currentPosition();
    // A stationary browser may return an older cached position. The successful
    // refresh still proves Rescue Mode is active now, so renew the server timestamp.
    await sendLocation(position, true, now());
  }

  function startWatch(refreshImmediately = false) {
    if (watchId !== null) return;
    if (!geolocation) throw new Error("Geolocation is unavailable in this browser.");
    watchId = geolocation.watchPosition(
      (position) => void sendLocation(position).catch(onLocationError),
      (error) => onLocationError(locationError(error)),
      { enableHighAccuracy: true, maximumAge: 60_000, timeout: 15_000 },
    );
    heartbeatId = setIntervalFn(
      () => void refreshCurrentLocation().catch(onLocationError),
      LOCATION_HEARTBEAT_MS,
    );
    if (refreshImmediately) void refreshCurrentLocation().catch(onLocationError);
  }

  function currentPosition() {
    if (!geolocation) return Promise.reject(new Error("Geolocation is unavailable in this browser."));
    return new Promise((resolve, reject) => {
      geolocation.getCurrentPosition(resolve, (error) => reject(locationError(error)), {
        enableHighAccuracy: true,
        maximumAge: 30_000,
        timeout: 15_000,
      });
    });
  }

  return {
    async getProfile() {
      return profiles.getProfile();
    },
    initialize(profile, locationFailure = () => {}) {
      onLocationError = locationFailure;
      if (profile?.isAvailableForSupport) startWatch(true);
    },
    async enable() {
      const position = await currentPosition();
      const profile = await profiles.updateSupportAvailability(true);
      try {
        await sendLocation(position, true);
        startWatch();
        return profile;
      } catch (error) {
        stopWatch();
        try { await profiles.updateSupportAvailability(false); }
        catch { /* The original location failure remains the actionable error. */ }
        throw error;
      }
    },
    async disable() {
      stopWatch();
      try {
        return await profiles.updateSupportAvailability(false);
      } catch (error) {
        startWatch(true);
        throw error;
      }
    },
    dispose: stopWatch,
  };
}

export const supportAvailabilityService = createSupportAvailabilityService();
