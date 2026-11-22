import { statisticsService, vietnamToday, addDays } from '../../services/statisticsService.js';
import { renderStatisticsOverview } from '../statistics.js';
import { loginPage } from '../../services/authService.js';
import { storage } from '../../utils/storage.js';

function element(tag, text, className) {
  const node = document.createElement(tag);
  if (text != null) node.textContent = text;
  if (className) node.className = className;
  return node;
}

// session is the server-verified result from app.js bootstrap, never a stored role.
export function mountRoleDashboard(root, session) {
  const admin = root.querySelector('[data-admin-dashboard]');
  const workspace = root.querySelector('[data-role-dashboard-content]');
  if (session?.loginType !== 'STAFF') return;
  if (session.role === 'Administrator') { admin.hidden = false; return; }
  if (!['Dispatcher', 'MapModerator'].includes(session.role)) return;
  admin.hidden = true;
  workspace.hidden = false;
  const heading = element('header', null, 'stats-heading');
  const titles = element('div');
  titles.append(element('h1', session.role === 'Dispatcher' ? 'Dispatcher Dashboard' : 'Map Moderation Dashboard'),
    element('p', session.role === 'Dispatcher' ? 'Monitor emergency requests and rescue performance.' : 'Monitor safety reports and map activity.'));
  heading.append(titles);
  const content = element('section'); content.setAttribute('aria-label', 'Dashboard statistics');
  workspace.replaceChildren(heading, content);
  const mapDashboard = session.role === 'MapModerator';
  let selectedTo = vietnamToday(), selectedFrom = addDays(selectedTo, -6);
  const filterControls = [];
  if (mapDashboard) {
    const filters = element('form', null, 'stats-filters'); filters.setAttribute('aria-label', 'Map statistics date range');
    const from = element('input'), to = element('input'); from.type = to.type = 'date';
    from.min = to.min = '2000-01-01'; from.max = to.max = vietnamToday();
    from.value = selectedFrom; to.value = selectedTo; from.required = to.required = true;
    const fromLabel = element('label', 'From'), toLabel = element('label', 'To'); fromLabel.append(from); toLabel.append(to);
    for (const days of [7, 30]) {
      const button = element('button', `Last ${days} days`, 'stats-refresh'); button.type = 'button';
      button.addEventListener('click', () => { to.value = vietnamToday(); from.value = addDays(to.value, 1 - days); selectedFrom = from.value; selectedTo = to.value; void load(); });
      filters.append(button); filterControls.push(button);
    }
    const apply = element('button', 'Apply dates', 'stats-apply'); apply.type = 'submit';
    filters.append(fromLabel, toLabel, apply); filterControls.push(from, to, apply);
    filters.addEventListener('submit', event => { event.preventDefault(); selectedFrom = from.value; selectedTo = to.value; void load(); });
    workspace.insertBefore(filters, content);
  }

  const context = element('p', null, 'stats-context');
  const message = element('p'); message.setAttribute('role', 'status'); message.setAttribute('aria-live', 'polite');
  const retry = element('button', 'Try again', 'stats-refresh'); retry.type = 'button'; retry.hidden = true;
  workspace.insertBefore(context, content);
  workspace.append(message, retry);
  const sessionId = storage.get('authSessionId');
  let disposed = false, sequence = 0, controller, loading = false;
  function dispose() {
    disposed = true; sequence++; controller?.abort();
    content.replaceChildren(); message.textContent = ''; context.textContent = ''; retry.hidden = true;
    content.setAttribute('aria-busy', 'false');
    window.removeEventListener('storage', onStorage);
    window.removeEventListener('pagehide', dispose);
    document.removeEventListener('sos:logout', dispose);
  }
  function onStorage() { if (storage.get('authSessionId') !== sessionId) dispose(); }
  function current(request) { return !disposed && request === sequence && storage.get('authSessionId') === sessionId; }
  async function load() {
    if (disposed || loading) return;
    loading = true;
    filterControls.forEach(control => control.disabled = true);
    const request = ++sequence;
    controller = new AbortController(); retry.hidden = true; message.textContent = '';
    content.setAttribute('aria-busy', 'true');
    content.replaceChildren(element('div', null, 'stats-loading'));
    const to = mapDashboard ? selectedTo : vietnamToday(), from = mapDashboard ? selectedFrom : addDays(to, -6);
    try {
      const data = await (mapDashboard ? statisticsService.mapOverview({ from, to }, { signal: controller.signal }) : statisticsService.dispatcherOverview({ from, to }, { signal: controller.signal }));
      if (!current(request)) { dispose(); return; }
      renderStatisticsOverview(content, data, { allowDetailLinks: mapDashboard, showHighlights: false, mapWeekly: mapDashboard, retryMap: () => void load() });
      context.textContent = `${data.range.from} → ${data.range.to} · Vietnam time (UTC+7)${to === vietnamToday() ? ' · today is incomplete' : ''}`;
      if (data.sections.length && !data.failures?.length && data.sections.every(section => section.total === 0)) message.textContent = 'No statistics available for this period.';
    } catch (error) {
      if (!current(request)) {
        const expired = !disposed && error.status === 401 && !storage.get('authSessionId');
        dispose();
        if (expired) window.location.replace(loginPage('STAFF'));
        return;
      }
      if (error.name === 'AbortError') return;
      content.replaceChildren();
      if (error.status === 401) { dispose(); window.location.replace(loginPage('STAFF')); return; }
      message.textContent = error.status === 403 ? 'You do not have permission to read these statistics.' : error.message || 'Statistics could not be loaded.';
      retry.hidden = error.status === 403;
    } finally {
      loading = false;
      filterControls.forEach(control => control.disabled = false);
      if (current(request)) content.setAttribute('aria-busy', 'false');
    }
  }
  retry.addEventListener('click', () => void load());
  window.addEventListener('pagehide', dispose, { once: true });
  window.addEventListener('storage', onStorage);
  document.addEventListener('sos:logout', dispose, { once: true });
  void load();
}
