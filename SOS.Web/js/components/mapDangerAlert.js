import {
  distanceMeters,
  distanceToDangerZoneMeters,
  distanceToRouteMeters,
} from "./mapSafetyVerification.js?v=20261125.5";

const ALERT_RADIUS_METERS = 50;
const EXIT_RADIUS_METERS = 80;
const EXIT_SAMPLE_COUNT = 2;
const REEVALUATE_INTERVAL_MS = 5_000;

export function mountMapDangerAlert(root, {
  getCheckpoints,
  getDangerousRoutes,
  getDangerZones,
  userId = "anonymous",
  geolocation = navigator.geolocation,
  onOpened,
  onAcknowledged,
} = {}) {
  const dialog = root.querySelector("[data-map-danger-alert]");
  if (!dialog) return null;

  const target = dialog.querySelector("[data-map-danger-alert-target]");
  const risk = dialog.querySelector("[data-map-danger-alert-risk]");
  const distance = dialog.querySelector("[data-map-danger-alert-distance]");
  const description = dialog.querySelector("[data-map-danger-alert-description]");
  const acknowledge = dialog.querySelector("[data-map-danger-alert-acknowledge]");
  const storageKey = `sos.map-danger-alerts:${userId}`;
  const acknowledgements = loadAcknowledgements(storageKey);
  const outsideSamples = new Map();
  const lifecycle = new AbortController();
  let currentAlert = null;
  let latestPosition = null;

  const checkPosition = (position) => {
    const location = {
      latitude: Number(position?.coords?.latitude),
      longitude: Number(position?.coords?.longitude),
    };
    if (![location.latitude, location.longitude].every(Number.isFinite)) return false;
    latestPosition = position;
    if (!dialog.hidden) return true;

    const candidates = collectCandidates({
      checkpoints: getCheckpoints?.() || [],
      dangerousRoutes: getDangerousRoutes?.() || [],
      dangerZones: getDangerZones?.() || [],
      location,
    });
    const candidatesByKey = new Map(candidates.map((item) => [item.key, item]));
    const accuracy = Number(position?.coords?.accuracy);
    const exitDistance = EXIT_RADIUS_METERS
      + (Number.isFinite(accuracy) && accuracy > 0 ? accuracy : 0);

    acknowledgements.forEach((_, key) => {
      const candidate = candidatesByKey.get(key);
      if (!candidate || candidate.distanceMeters < exitDistance) {
        outsideSamples.delete(key);
        return;
      }
      const sampleCount = (outsideSamples.get(key) || 0) + 1;
      if (sampleCount < EXIT_SAMPLE_COUNT) {
        outsideSamples.set(key, sampleCount);
        return;
      }
      outsideSamples.delete(key);
      acknowledgements.delete(key);
      saveAcknowledgements(storageKey, acknowledgements);
    });

    const alert = candidates
      .filter((candidate) => {
        if (candidate.distanceMeters > ALERT_RADIUS_METERS) return false;
        const previous = acknowledgements.get(candidate.key);
        return !previous || riskPriority(candidate.riskLevel) > riskPriority(previous.riskLevel);
      })
      .sort((first, second) => riskPriority(second.riskLevel) - riskPriority(first.riskLevel)
        || first.distanceMeters - second.distanceMeters)[0];
    if (!alert) return false;

    currentAlert = alert;
    target.textContent = `You are approaching a ${alert.typeLabel}: ${alert.name}.`;
    risk.textContent = `Risk level: ${String(alert.riskLevel || "unknown").toUpperCase()}`;
    distance.textContent = `Distance: about ${Math.round(alert.distanceMeters)} m`;
    const details = String(alert.description || "").trim();
    description.textContent = details;
    description.hidden = !details;
    onOpened?.(alert);
    dialog.hidden = false;
    acknowledge?.focus();
    return true;
  };

  acknowledge?.addEventListener("click", () => {
    if (!currentAlert) return;
    const acknowledgedAlert = currentAlert;
    acknowledgements.set(acknowledgedAlert.key, {
      riskLevel: acknowledgedAlert.riskLevel,
      acknowledgedAt: new Date().toISOString(),
    });
    outsideSamples.delete(acknowledgedAlert.key);
    saveAcknowledgements(storageKey, acknowledgements);
    currentAlert = null;
    dialog.hidden = true;
    onAcknowledged?.(acknowledgedAlert);
    if (latestPosition) checkPosition(latestPosition);
  }, { signal: lifecycle.signal });

  const watchId = typeof geolocation?.watchPosition === "function"
    ? geolocation.watchPosition(checkPosition, () => {}, {
        enableHighAccuracy: true,
        maximumAge: 30_000,
        timeout: 15_000,
      })
    : null;
  const reevaluateTimer = window.setInterval(() => {
    if (latestPosition) checkPosition(latestPosition);
  }, REEVALUATE_INTERVAL_MS);

  return {
    checkPosition,
    isOpen: () => !dialog.hidden,
    dispose: () => {
      lifecycle.abort();
      window.clearInterval(reevaluateTimer);
      if (watchId !== null && typeof geolocation?.clearWatch === "function") {
        geolocation.clearWatch(watchId);
      }
    },
  };
}

export function collectCandidates({
  checkpoints = [],
  dangerousRoutes = [],
  dangerZones = [],
  location,
  now = Date.now(),
}) {
  if (!location) return [];
  const candidates = [];
  const active = (item) => item?.status === "approved"
    && (!item.expiresAt || Date.parse(item.expiresAt) > now);
  checkpoints.forEach((item) => {
    if (!active(item) || (item.visibility ?? "public") !== "public") return;
    candidates.push(createCandidate(
      "checkpoint",
      item.checkpointId,
      item.checkpointName || "Safety checkpoint",
      item.description,
      item.riskLevel,
      distanceMeters(location, item),
    ));
  });
  dangerousRoutes.forEach((item) => {
    if (!active(item) || (item.visibility ?? "public") !== "public") return;
    candidates.push(createCandidate(
      "dangerous_route",
      item.routeId,
      item.routeName || "Dangerous route",
      item.description,
      item.riskLevel,
      distanceToRouteMeters(location, item),
    ));
  });
  dangerZones.forEach((item) => {
    if (!active(item)) return;
    candidates.push(createCandidate(
      "danger_zone",
      item.zoneId,
      item.zoneName || "Danger zone",
      item.description,
      item.riskLevel,
      distanceToDangerZoneMeters(location, item),
    ));
  });
  return candidates.filter((item) => Number.isFinite(item.distanceMeters));
}

function createCandidate(targetType, targetId, name, description, riskLevel, distance) {
  return {
    key: `${targetType}:${targetId}`,
    targetType,
    targetId,
    name,
    description,
    riskLevel: riskLevel || "unknown",
    distanceMeters: distance,
    typeLabel: targetType === "checkpoint"
      ? "checkpoint"
      : targetType === "dangerous_route"
        ? "dangerous route"
        : "danger zone",
  };
}

function riskPriority(value) {
  return { critical: 4, high: 3, medium: 2, low: 1 }[String(value || "").toLowerCase()] || 0;
}

function loadAcknowledgements(key) {
  try {
    const parsed = JSON.parse(window.localStorage.getItem(key) || "[]");
    return new Map(Array.isArray(parsed) ? parsed : []);
  } catch {
    return new Map();
  }
}

function saveAcknowledgements(key, acknowledgements) {
  try {
    window.localStorage.setItem(key, JSON.stringify([...acknowledgements.entries()]));
  } catch {
    // A blocked storage area must not prevent a safety warning from working.
  }
}
