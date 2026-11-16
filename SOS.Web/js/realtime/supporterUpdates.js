// Re-fetch authorized REST data after invalidations; collapse bursts and retain a trailing refresh.
export function subscribeSupporterUpdates(refresh, events = document) {
  let timer, running = false, dirty = false, stopped = false;
  const names = ['sos:supporter-registration-changed', 'sos:supporter-registration-sync', 'sos:account-changed', 'sos:account-sync'];
  function schedule() {
    if (stopped) return;
    dirty = true;
    if (!running && timer === undefined) timer = setTimeout(flush, 250);
  }
  async function flush() {
    timer = undefined;
    if (stopped) return;
    running = true; dirty = false;
    try { await refresh(); }
    finally { running = false; if (dirty && !stopped) schedule(); }
  }
  function visible() { if (events.visibilityState === 'visible') schedule(); }
  function stop() {
    stopped = true; clearTimeout(timer);
    names.forEach(name => events.removeEventListener(name, schedule));
    events.removeEventListener('visibilitychange', visible);
    events.removeEventListener('sos:logout', stop);
  }
  names.forEach(name => events.addEventListener(name, schedule));
  events.addEventListener('visibilitychange', visible);
  events.addEventListener('sos:logout', stop);
  return stop;
}
