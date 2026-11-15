// Coalesce bursts of invalidations; REST remains authoritative for filters and permissions.
export function subscribeReportUpdates(refresh, events = document) {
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
    schedule();
  }
  function visible() { if (events.visibilityState === 'visible') schedule(); }
  function stop() {
    stopped = true; clearTimeout(timer);
    events.removeEventListener('sos:report-changed', changed);
    events.removeEventListener('sos:report-sync', schedule);
    events.removeEventListener('sos:account-changed', schedule);
    events.removeEventListener('visibilitychange', visible);
    events.removeEventListener('sos:logout', stop);
  }
  events.addEventListener('sos:report-changed', changed);
  events.addEventListener('sos:report-sync', schedule);
  events.addEventListener('sos:account-changed', schedule);
  events.addEventListener('visibilitychange', visible);
  events.addEventListener('sos:logout', stop);
  return stop;
}
