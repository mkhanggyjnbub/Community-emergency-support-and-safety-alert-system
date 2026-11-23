export const SUPPORTER_PRESENCE_HEARTBEAT_MS = 30_000;

export function createSupporterPresenceHeartbeat({
  send,
  intervalMs = SUPPORTER_PRESENCE_HEARTBEAT_MS,
  setIntervalFn = globalThis.setInterval,
  clearIntervalFn = globalThis.clearInterval,
  onError = () => {},
} = {}) {
  if (typeof send !== "function") throw new TypeError("A heartbeat sender is required.");

  let intervalId = null;
  let pending = null;

  function pulse() {
    if (pending) return pending;
    const request = Promise.resolve()
      .then(send)
      .catch(onError)
      .finally(() => {
        if (pending === request) pending = null;
      });
    pending = request;
    return request;
  }

  return {
    start() {
      if (intervalId !== null) return pending ?? Promise.resolve();
      const firstPulse = pulse();
      intervalId = setIntervalFn(() => void pulse(), intervalMs);
      return firstPulse;
    },
    stop() {
      if (intervalId !== null) clearIntervalFn(intervalId);
      intervalId = null;
    },
  };
}
