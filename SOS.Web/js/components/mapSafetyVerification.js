import { mapService } from "../services/mapService.js?v=20261104.2";

const CHECKPOINT_RADIUS_METERS = 250;
const ROUTE_RADIUS_METERS = 150;

export function isSafetyVerificationDue(item, now = Date.now()) {
  const eligibleAt = Date.parse(item?.verificationEligibleAt || "");
  const expiresAt = Date.parse(item?.expiresAt || "");
  return item?.status === "approved"
    && item?.visibility === "public"
    && Number.isFinite(eligibleAt)
    && Number.isFinite(expiresAt)
    && eligibleAt <= now
    && now < expiresAt;
}

export function selectNearestSafetyTarget({
  checkpoints = [],
  dangerousRoutes = [],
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
    }, distanceMeters(location, checkpoint), CHECKPOINT_RADIUS_METERS);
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
    }, distanceToRouteMeters(location, route), ROUTE_RADIUS_METERS);
  });
  return selected;
}

export async function mountMapSafetyVerification(root, {
  getCheckpoints,
  getDangerousRoutes,
  service = mapService,
  geolocation = navigator.geolocation,
} = {}) {
  const dialog = root.querySelector("[data-safety-verification-dialog]");
  if (!dialog || !geolocation) return null;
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
  closeButtons.forEach((button) => button.addEventListener("click", close));
  dialog.addEventListener("click", (event) => {
    if (event.target === dialog) close();
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !dialog.hidden) close();
  });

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
      status.textContent = result.targetArchived
        ? "Thank you. This warning is now marked as safe."
        : result.targetExtended
          ? "Thank you. This warning has been extended."
          : "Thank you. Your update has been recorded.";
      window.setTimeout(close, 1100);
    } catch (error) {
      status.textContent = error.message || "Unable to send your update. Please try again.";
    } finally {
      busy = false;
      answerButtons.forEach((item) => { item.disabled = false; });
    }
  }));

  const watchId = geolocation.watchPosition((position) => {
    if (!dialog.hidden || Date.now() - lastPromptAt < 60_000) return;
    const location = {
      latitude: Number(position.coords.latitude),
      longitude: Number(position.coords.longitude),
    };
    const target = selectNearestSafetyTarget({
      checkpoints: getCheckpoints?.() || [],
      dangerousRoutes: getDangerousRoutes?.() || [],
      location,
      submitted,
      prompted,
    });
    if (!target) return;
    prompted.add(target.key);
    currentTarget = { ...target, location };
    lastPromptAt = Date.now();
    title.textContent = target.name;
    meta.textContent = `${target.type === "checkpoint" ? "Safety checkpoint" : "Dangerous route"} · ${remainingLabel(target.expiresAt)}`;
    status.textContent = "";
    dialog.hidden = false;
    dialog.querySelector("[data-safety-verification-answer]")?.focus();
  }, () => {}, {
    enableHighAccuracy: true,
    maximumAge: 30_000,
    timeout: 15_000,
  });

  return { dispose: () => geolocation.clearWatch(watchId) };
}

function remainingLabel(value) {
  const milliseconds = Date.parse(value || "") - Date.now();
  if (!Number.isFinite(milliseconds) || milliseconds <= 0) return "Expiring soon";
  const minutes = Math.max(1, Math.floor(milliseconds / 60_000));
  return minutes >= 60 ? `${Math.floor(minutes / 60)}h remaining` : `${minutes}m remaining`;
}

function distanceMeters(first, second) {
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

function distanceToRouteMeters(location, route) {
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
