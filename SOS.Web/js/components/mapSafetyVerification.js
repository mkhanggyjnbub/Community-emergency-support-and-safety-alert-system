import { mapService } from "../services/mapService.js?v=20261104.2";

const VERIFICATION_RADIUS_METERS = 10;
const VERIFICATION_REEVALUATE_INTERVAL_MS = 5_000;
const MIN_PROMPT_INTERVAL_MS = 5_000;

export function isSafetyVerificationDue(item, now = Date.now()) {
  const eligibleAt = Date.parse(item?.verificationEligibleAt || "");
  const expiresAt = Date.parse(item?.expiresAt || "");
  return item?.status === "approved"
    && (item?.visibility ?? "public") === "public"
    && Number.isFinite(eligibleAt)
    && Number.isFinite(expiresAt)
    && eligibleAt <= now
    && now < expiresAt;
}

export function selectNearestSafetyTarget({
  checkpoints = [],
  dangerousRoutes = [],
  dangerZones = [],
  location,
  submitted = new Set(),
  prompted = new Set(),
  now = Date.now(),
}) {
  if (!location) return null;
  let selected = null;
  const consider = (target, distance, radius) => {
    if (!Number.isFinite(distance) || distance > radius) return;
    if (!selected || distance < selected.distance) selected = { ...target, distance };
  };

  checkpoints.forEach((checkpoint) => {
    const key = `checkpoint:${checkpoint.checkpointId}`;
    if (!isSafetyVerificationDue(checkpoint, now)
      || submitted.has(key) || prompted.has(key)) return;
    consider({
      key,
      type: "checkpoint",
      id: checkpoint.checkpointId,
      name: checkpoint.checkpointName || "Safety checkpoint",
      expiresAt: checkpoint.expiresAt,
    }, distanceMeters(location, checkpoint), VERIFICATION_RADIUS_METERS);
  });

  dangerousRoutes.forEach((route) => {
    const key = `dangerous_route:${route.routeId}`;
    if (!isSafetyVerificationDue(route, now)
      || submitted.has(key) || prompted.has(key)) return;
    consider({
      key,
      type: "dangerous_route",
      id: route.routeId,
      name: route.routeName || "Dangerous route",
      expiresAt: route.expiresAt,
    }, distanceToRouteMeters(location, route), VERIFICATION_RADIUS_METERS);
  });

  dangerZones.forEach((zone) => {
    const key = `danger_zone:${zone.zoneId}`;
    if (!isSafetyVerificationDue(zone, now)
      || submitted.has(key) || prompted.has(key)) return;
    consider({
      key,
      type: "danger_zone",
      id: zone.zoneId,
      name: zone.zoneName || "Danger zone",
      expiresAt: zone.expiresAt,
    }, distanceToDangerZoneMeters(location, zone), VERIFICATION_RADIUS_METERS);
  });
  return selected;
}

export async function mountMapSafetyVerification(root, {
  getCheckpoints,
  getDangerousRoutes,
  getDangerZones,
  onTargetChanged,
  canPrompt,
  service = mapService,
  geolocation = navigator.geolocation,
} = {}) {
  const dialog = root.querySelector("[data-safety-verification-dialog]");
  if (!dialog) return null;
  const title = dialog.querySelector("[data-safety-verification-title]");
  const meta = dialog.querySelector("[data-safety-verification-meta]");
  const status = dialog.querySelector("[data-safety-verification-status]");
  const answerButtons = [...dialog.querySelectorAll("[data-safety-verification-answer]")];
  const closeButtons = [...dialog.querySelectorAll("[data-safety-verification-close]")];
  const submitted = new Set();
  const prompted = new Set();
  let currentTarget = null;
  let busy = false;
  let lastPromptAt = 0;
  let closeTimer = null;
  let latestPosition = null;
  const lifecycle = new AbortController();

  try {
    const targets = await service.loadSubmittedSafetyVerifications();
    targets.forEach((item) => submitted.add(`${item.targetType}:${item.targetId}`));
  } catch (error) {
    if (error.status !== 401 && error.status !== 403) {
      console.warn("Safety verification history could not be loaded.", error);
    }
    return null;
  }

  const close = () => {
    if (busy) return;
    dialog.hidden = true;
    currentTarget = null;
  };
  closeButtons.forEach((button) => button.addEventListener("click", close, {
    signal: lifecycle.signal,
  }));
  dialog.addEventListener("click", (event) => {
    if (event.target === dialog) close();
  }, { signal: lifecycle.signal });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !dialog.hidden) close();
  }, { signal: lifecycle.signal });

  answerButtons.forEach((button) => button.addEventListener("click", async () => {
    if (!currentTarget || busy) return;
    busy = true;
    answerButtons.forEach((item) => { item.disabled = true; });
    status.textContent = "Sending your update...";
    try {
      const result = await service.submitSafetyVerification({
        targetType: currentTarget.type,
        targetId: currentTarget.id,
        response: button.dataset.safetyVerificationAnswer,
        latitude: currentTarget.location.latitude,
        longitude: currentTarget.location.longitude,
      });
      submitted.add(currentTarget.key);
      if (result.targetArchived || result.targetExtended) {
        Promise.resolve(onTargetChanged?.(result)).catch((error) => {
          console.warn("The verified map item could not be refreshed.", error);
        });
      }
      status.textContent = result.targetArchived
        ? "Thank you. This warning is now marked as safe."
        : result.targetExtended
          ? "Thank you. This warning has been extended."
          : "Thank you. Your update has been recorded.";
      closeTimer = window.setTimeout(close, 1100);
    } catch (error) {
      if (error.status === 404 && currentTarget) {
        const unavailableTarget = currentTarget;
        status.textContent = "This warning is no longer active. The map is being updated.";
        Promise.resolve(onTargetChanged?.({
          targetType: unavailableTarget.type,
          targetId: unavailableTarget.id,
          targetUnavailable: true,
        })).catch((refreshError) => {
          console.warn("The unavailable map item could not be refreshed.", refreshError);
        });
        closeTimer = window.setTimeout(close, 1500);
      } else {
        status.textContent = error.message || "Unable to send your update. Please try again.";
      }
    } finally {
      busy = false;
      answerButtons.forEach((item) => { item.disabled = false; });
    }
  }, { signal: lifecycle.signal }));

  const checkPosition = (position) => {
    const location = {
      latitude: Number(position?.coords?.latitude),
      longitude: Number(position?.coords?.longitude),
    };
    if (![location.latitude, location.longitude].every(Number.isFinite)) return;
    latestPosition = position;
    if (canPrompt && !canPrompt()) return;
    if (!dialog.hidden || Date.now() - lastPromptAt < MIN_PROMPT_INTERVAL_MS) return;
    const target = selectNearestSafetyTarget({
      checkpoints: getCheckpoints?.() || [],
      dangerousRoutes: getDangerousRoutes?.() || [],
      dangerZones: getDangerZones?.() || [],
      location,
      submitted,
      prompted,
    });
    if (!target) return;
    prompted.add(target.key);
    currentTarget = { ...target, location };
    lastPromptAt = Date.now();
    title.textContent = target.name;
    const targetLabel = target.type === "checkpoint"
      ? "Safety checkpoint"
      : target.type === "dangerous_route"
        ? "Dangerous route"
        : "Danger zone";
    meta.textContent = `${targetLabel} · ${remainingLabel(target.expiresAt)}`;
    status.textContent = "";
    dialog.hidden = false;
    dialog.querySelector("[data-safety-verification-answer]")?.focus();
  };

  const watchId = typeof geolocation?.watchPosition === "function"
    ? geolocation.watchPosition(checkPosition, () => {}, {
        enableHighAccuracy: true,
        maximumAge: 30_000,
        timeout: 15_000,
      })
    : null;
  const reevaluateTimer = window.setInterval(() => {
    if (latestPosition) checkPosition(latestPosition);
  }, VERIFICATION_REEVALUATE_INTERVAL_MS);

  return {
    checkPosition,
    suspend: () => {
      if (busy || !currentTarget) return false;
      prompted.delete(currentTarget.key);
      dialog.hidden = true;
      currentTarget = null;
      return true;
    },
    dispose: () => {
      lifecycle.abort();
      if (closeTimer !== null) window.clearTimeout(closeTimer);
      window.clearInterval(reevaluateTimer);
      if (watchId !== null && typeof geolocation?.clearWatch === "function") {
        geolocation.clearWatch(watchId);
      }
    },
  };
}

function remainingLabel(value) {
  const milliseconds = Date.parse(value || "") - Date.now();
  if (!Number.isFinite(milliseconds) || milliseconds <= 0) return "Expiring soon";
  const minutes = Math.max(1, Math.floor(milliseconds / 60_000));
  return minutes >= 60 ? `${Math.floor(minutes / 60)}h remaining` : `${minutes}m remaining`;
}

export function distanceMeters(first, second) {
  const latitude1 = Number(first.latitude);
  const longitude1 = Number(first.longitude);
  const latitude2 = Number(second.latitude);
  const longitude2 = Number(second.longitude);
  if (![latitude1, longitude1, latitude2, longitude2].every(Number.isFinite)) return Infinity;
  const radians = (value) => value * Math.PI / 180;
  const latitudeDelta = radians(latitude2 - latitude1);
  const longitudeDelta = radians(longitude2 - longitude1);
  const a = Math.sin(latitudeDelta / 2) ** 2
    + Math.cos(radians(latitude1)) * Math.cos(radians(latitude2))
    * Math.sin(longitudeDelta / 2) ** 2;
  return 6_371_000 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
}

export function distanceToRouteMeters(location, route) {
  const points = Array.isArray(route.pathCoordinates) && route.pathCoordinates.length >= 2
    ? route.pathCoordinates
    : [
        { latitude: route.startLatitude, longitude: route.startLongitude },
        { latitude: route.endLatitude, longitude: route.endLongitude },
      ];
  let nearest = Infinity;
  for (let index = 0; index < points.length - 1; index += 1) {
    nearest = Math.min(nearest, distanceToSegmentMeters(location, points[index], points[index + 1]));
  }
  return nearest;
}

export function distanceToDangerZoneMeters(location, zone) {
  const boundary = Array.isArray(zone?.boundary) ? zone.boundary : [];
  if (boundary.length < 3) return Infinity;
  if (pointInPolygon(location, boundary)) return 0;
  let nearest = Infinity;
  for (let index = 0; index < boundary.length; index += 1) {
    nearest = Math.min(nearest, distanceToSegmentMeters(
      location,
      boundary[index],
      boundary[(index + 1) % boundary.length],
    ));
  }
  return nearest;
}

function pointInPolygon(point, boundary) {
  let inside = false;
  for (let current = 0, previous = boundary.length - 1;
    current < boundary.length;
    previous = current, current += 1) {
    const currentPoint = boundary[current];
    const previousPoint = boundary[previous];
    const intersects = (Number(currentPoint.latitude) > Number(point.latitude))
        !== (Number(previousPoint.latitude) > Number(point.latitude))
      && Number(point.longitude) < (Number(previousPoint.longitude) - Number(currentPoint.longitude))
        * (Number(point.latitude) - Number(currentPoint.latitude))
        / (Number(previousPoint.latitude) - Number(currentPoint.latitude))
        + Number(currentPoint.longitude);
    if (intersects) inside = !inside;
  }
  return inside;
}

function distanceToSegmentMeters(point, start, end) {
  const latitudeScale = 111_320;
  const longitudeScale = latitudeScale * Math.cos(Number(point.latitude) * Math.PI / 180);
  const x1 = (Number(start.longitude) - Number(point.longitude)) * longitudeScale;
  const y1 = (Number(start.latitude) - Number(point.latitude)) * latitudeScale;
  const x2 = (Number(end.longitude) - Number(point.longitude)) * longitudeScale;
  const y2 = (Number(end.latitude) - Number(point.latitude)) * latitudeScale;
  if (![x1, y1, x2, y2].every(Number.isFinite)) return Infinity;
  const dx = x2 - x1;
  const dy = y2 - y1;
  const lengthSquared = dx * dx + dy * dy;
  const ratio = lengthSquared === 0 ? 0 : Math.max(0, Math.min(1, -(x1 * dx + y1 * dy) / lengthSquared));
  return Math.hypot(x1 + ratio * dx, y1 + ratio * dy);
}
