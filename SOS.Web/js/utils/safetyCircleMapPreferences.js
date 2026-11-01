const PREFERENCE_KEY = "sos:safety-circle-map-circles";

function readPreference(userId) {
  try {
    const stored = JSON.parse(sessionStorage.getItem(PREFERENCE_KEY) || "null");
    if (String(stored?.userId) !== String(userId) || !Array.isArray(stored?.circleIds)) return [];
    return stored.circleIds.map(String);
  } catch {
    return [];
  }
}

export function getVisibleSafetyCircleIds(userId) {
  return new Set(readPreference(userId));
}

export function isSafetyCircleVisible(userId, circleId) {
  return getVisibleSafetyCircleIds(userId).has(String(circleId));
}

export function setSafetyCircleVisible(userId, circleId, visible) {
  const circleIds = getVisibleSafetyCircleIds(userId);
  const normalizedCircleId = String(circleId);
  if (visible) circleIds.add(normalizedCircleId);
  else circleIds.delete(normalizedCircleId);

  try {
    sessionStorage.setItem(PREFERENCE_KEY, JSON.stringify({
      userId: String(userId),
      circleIds: [...circleIds],
    }));
  } catch {
    // The current page still reflects the selection if browser storage is unavailable.
  }

  document.dispatchEvent(new CustomEvent("sos:circle-map-preference-changed", {
    detail: { userId: String(userId), circleId: normalizedCircleId, visible },
  }));
}
