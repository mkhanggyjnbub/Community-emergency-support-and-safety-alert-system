// Coalesce bursts of invalidations; REST remains authoritative for filters and permissions.
export function subscribeAccountUpdates(refresh, getType, events = document) {
  if (!events?.addEventListener) return () => {};
  let timer, running = false, dirty = false, stopped = false;
  async function flush() {
    timer = undefined;
    if (stopped || running) return;
    running = true; dirty = false;
    try { await refresh(); }
    finally {
      running = false;
      if (dirty && !stopped) schedule();
    }
  }
  function schedule() {
    if (stopped) return;
    dirty = true;
    if (!running && timer === undefined) timer = setTimeout(() => void flush(), 250);
  }
  function changed(event) {
    if (event.detail?.accountType === getType()) schedule();
  }
  function visible() { if (events.visibilityState === 'visible') schedule(); }
  function stop() {
    stopped = true; clearTimeout(timer);
    events.removeEventListener('sos:account-changed', changed);
    events.removeEventListener('sos:account-sync', schedule);
    events.removeEventListener('visibilitychange', visible);
    events.removeEventListener('sos:logout', stop);
  }
  events.addEventListener('sos:account-changed', changed);
  events.addEventListener('sos:account-sync', schedule);
  events.addEventListener('visibilitychange', visible);
  events.addEventListener('sos:logout', stop);
  return stop;
}
