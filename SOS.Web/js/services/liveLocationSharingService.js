import { safetyCircleApi } from "../api/safetyCircleApi.js";

const UPDATE_INTERVAL_MS = 5000;
const INTENT_KEY = "sos:live-location-intent";
let watch = null;
let currentUserId = null;
let currentStatus = { active: false };

function intentFor(userId) {
  try { return JSON.parse(sessionStorage.getItem(INTENT_KEY) || "null")?.userId === userId; }
  catch { return false; }
}

function setIntent(userId) {
  sessionStorage.setItem(INTENT_KEY, JSON.stringify({ userId }));
}

function clearLocal() {
  const previous = watch;
  watch = null;
  if (previous?.id != null) navigator.geolocation.clearWatch(previous.id);
  if (previous?.expiryTimer) window.clearTimeout(previous.expiryTimer);
  return previous;
}

function publishStatus(status) {
  currentStatus = status;
  document.dispatchEvent(new CustomEvent("sos:my-location-status", { detail: status }));
}

function beginWatch(duration, restoring = false) {
  if (watch) return;
  if (!navigator.geolocation) throw new Error("Geolocation is unavailable in this browser.");
  const activeWatch = { id: null, started: restoring, busy: false, lastSent: 0, pending: null, expiryTimer: null };
  watch = activeWatch;
  const fail = async (error) => {
    if (watch !== activeWatch) return;
    clearLocal();
    sessionStorage.removeItem(INTENT_KEY);
    if (activeWatch.pending) {
      try { await activeWatch.pending; } catch { /* A failed start leaves nothing to stop. */ }
    }
    if (activeWatch.started || activeWatch.pending) {
      try { await safetyCircleApi.stopLiveLocation(); }
      catch (stopError) { error = new Error(`Could not confirm location sharing stopped: ${stopError.message}`); }
    }
    publishStatus({ active: false });
    document.dispatchEvent(new CustomEvent("sos:my-location-error", { detail: error }));
  };
  try {
    activeWatch.id = navigator.geolocation.watchPosition(async (position) => {
      if (watch !== activeWatch || activeWatch.busy) return;
      const now = Date.now();
      if (activeWatch.started && now - activeWatch.lastSent < UPDATE_INTERVAL_MS) return;
      const sample = {
        latitude: position.coords.latitude,
        longitude: position.coords.longitude,
        accuracy: position.coords.accuracy,
        capturedAt: new Date(position.timestamp).toISOString(),
      };
      activeWatch.busy = true;
      try {
        activeWatch.pending = activeWatch.started
          ? safetyCircleApi.updateLiveLocation(sample)
          : safetyCircleApi.startLiveLocation({ ...sample, duration });
        const state = await activeWatch.pending;
        if (watch !== activeWatch) return;
        activeWatch.started = true;
        activeWatch.lastSent = now;
        setIntent(currentUserId);
        if (state.expiresAt && !activeWatch.expiryTimer) {
          activeWatch.expiryTimer = window.setTimeout(() => {
            clearLocal();
            sessionStorage.removeItem(INTENT_KEY);
            publishStatus({ active: false });
          }, Math.max(0, Date.parse(state.expiresAt) - Date.now()));
        }
        publishStatus({ active: true, expiresAt: state.expiresAt, lastCapturedAt: state.capturedAt });
      } catch (error) {
        if (!activeWatch.started || [401, 403, 404, 409].includes(error?.status)) await fail(error);
        else document.dispatchEvent(new CustomEvent("sos:my-location-error", { detail: error }));
      } finally {
        activeWatch.busy = false;
        activeWatch.pending = null;
      }
    }, (error) => {
      void fail(error.code === 1
        ? new Error("Location permission was denied. Allow location access to share.")
        : new Error("Your location could not be determined. Please try again."));
    }, { enableHighAccuracy: true, maximumAge: UPDATE_INTERVAL_MS, timeout: 15000 });
  } catch (error) {
    clearLocal();
    throw error;
  }
}

export const liveLocationSharingService = {
  isWatching: () => watch !== null,
  getStatus: () => currentStatus,
  clearLocal,
  async initialize(userId) {
    currentUserId = userId;
    const status = await safetyCircleApi.getMyLiveLocationStatus();
    publishStatus(status);
    if (!status.active) sessionStorage.removeItem(INTENT_KEY);
    else if (intentFor(userId)) beginWatch("untilStopped", true);
    return status;
  },
  async refreshStatus() {
    const status = await safetyCircleApi.getMyLiveLocationStatus();
    publishStatus(status);
    if (!status.active) {
      clearLocal();
      sessionStorage.removeItem(INTENT_KEY);
    }
    return status;
  },
  start(duration) {
    beginWatch(duration);
  },
  async stop() {
    const previous = clearLocal();
    sessionStorage.removeItem(INTENT_KEY);
    if (previous?.pending) {
      try { await previous.pending; } catch { /* Stop remains idempotent. */ }
    }
    await safetyCircleApi.stopLiveLocation();
    publishStatus({ active: false });
  },
};

document.addEventListener("sos:location-stopped", (event) => {
  if (event.detail?.userId === currentUserId) {
    void liveLocationSharingService.refreshStatus().catch((error) => {
      document.dispatchEvent(new CustomEvent("sos:my-location-error", { detail: error }));
    });
  }
});
