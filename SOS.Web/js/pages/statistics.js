import { statisticsService, vietnamToday, addDays, MAP_STATISTICS_KINDS } from '../services/statisticsService.js';
import { loginPage } from '../services/authService.js';
import { createTrendChart, createDistribution } from '../components/statisticsCharts.js';

function el(tag, text, className) {
  const element = document.createElement(tag);
  if (text != null) element.textContent = text;
  if (className) element.className = className;
  return element;
}
export function formatStatistic(value, unit = 'count') {
  if (value == null || !Number.isFinite(Number(value))) return '—';
  if (unit === 'seconds') {
    const seconds = Math.round(value);
    return seconds < 60 ? `${seconds}s` : `${Math.floor(seconds / 60)}m ${seconds % 60}s`;
  }
  return new Intl.NumberFormat('en-GB', { maximumFractionDigits: unit === 'percent' || unit === 'points' ? 1 : 0 }).format(value) + (unit === 'percent' ? '%' : '');
}
export function statisticsDetailUrl(kind, range) {
  return `statistics-detail.html#${new URLSearchParams({ kind, from: range.from, to: range.to })}`;
}
function comparison(section) {
  if (section.changePercent == null) return `${section.previousTotal.toLocaleString()} in previous period · percentage unavailable`;
  return `${section.changePercent > 0 ? '+' : ''}${section.changePercent}% vs previous period`;
}
function metricTile(metric) {
  const tile = el('article', null, 'stats-kpi');
  tile.append(el('p', metric.label), el('strong', formatStatistic(metric.value, metric.unit)));
  if (metric.note) tile.append(el('span', metric.note, 'stats-change'));
  return tile;
}
export function renderStatisticsOverview(container, data, { allowDetailLinks = true, showHighlights = true, mapWeekly = false } = {}) {
  const range = { from: data.range.from, to: data.range.to };
  const highlights = el('div', null, 'stats-kpis'), cards = el('div', null, 'stats-cards');
  const icons = { checkpoints: '⌖', 'dangerous-routes': '↝', 'danger-zones': '△', sos: '⌁', users: '♧', rescue: '♡', 'false-sos': '!' };
  const captions = { checkpoints: 'New checkpoints in selected period', 'dangerous-routes': 'New routes in selected period', 'danger-zones': 'New zones in selected period', sos: 'SOS triggered', users: 'New registrations', rescue: 'Rescue assignments', 'false-sos': 'Confirmed false SOS' };
  for (const section of data.sections) {
    const kpi = metricTile({ label: captions[section.kind], value: section.total });
    kpi.append(el('span', comparison(section), 'stats-change')); highlights.append(kpi);
    const card = el(allowDetailLinks ? 'a' : 'article', null, `stats-card stats-card--${section.kind}`);
    if (allowDetailLinks) card.href = statisticsDetailUrl(section.kind, range);
    const header = el('div', null, 'stats-card-head'), icon = el('span', icons[section.kind], 'stats-icon'); icon.setAttribute('aria-hidden', 'true');
    header.append(icon, el('h2', section.title));
    if (allowDetailLinks) header.append(el('span', 'View trends', 'stats-tag'));
    card.append(header, el('p', section.description, 'stats-muted'));
    const metrics = el('div', null, 'stats-card-metrics');
    const keys = { sos: ['open', 'resolved', 'resolvedRate'], users: ['accounts', 'supporters', 'verified'], rescue: ['completed', 'responseSeconds', 'completionRate'], 'false-sos': ['falseRate', 'deducted', 'automatic'] };
    const mapKind = MAP_STATISTICS_KINDS.includes(section.kind);
    const metricKeys = mapKind ? (mapWeekly ? ['records', 'weekly', 'weeklyGrowth'] : ['records', 'total', 'active']) : keys[section.kind];
    for (const key of metricKeys) {
      const metric = section.metrics.find(m => m.key === key); if (!metric) continue;
      const item = el('div'); item.append(el('small', metric.label), el('strong', formatStatistic(metric.value, metric.unit))); metrics.append(item);
    }
    card.append(metrics);
    if (mapKind) {
      const growth = section.metrics.find(m => m.key === 'weeklyGrowth');
      const previous = section.metrics.find(m => m.key === 'previousWeekly');
      const difference = section.metrics.find(m => m.key === 'weeklyDifference');
      card.append(el('span', `Week to date vs same elapsed time last week: ${formatStatistic(previous?.value)} previous · difference ${formatStatistic(difference?.value)} · growth ${formatStatistic(growth?.value, 'percent')}`, 'stats-change'));
    }
    if (section.kind === 'users') card.append(el('span', 'Current account totals · chart shows new registrations', 'stats-change'));
    card.append(createTrendChart(section.trend, { compact: true, label: `${section.title}: daily counts` }));
    if (allowDetailLinks) {
      const footer = el('div', null, 'stats-card-link'); footer.append(el('span', 'Explore statistics'), el('span', '→')); card.append(footer);
    }
    cards.append(card);
  }
  container.replaceChildren(...(showHighlights ? [highlights, cards] : [cards]));
}
export function renderStatisticsDetail(container, data, changePage) {
  const section = data.section, metrics = el('div', null, 'stats-kpis');
  for (const metric of section.metrics) metrics.append(metricTile(metric));
  const trend = el('article', null, 'stats-panel'); trend.append(el('h2', MAP_STATISTICS_KINDS.includes(section.kind) ? 'Records created over time' : section.kind === 'users' ? 'Registrations over time' : section.kind === 'rescue' ? 'Assignments over time' : 'SOS triggered over time'), el('p', comparison(section), 'stats-muted'), createTrendChart(section.trend, { label: `${section.title}: daily counts` }));
  const breakdowns = el('div', null, 'stats-detail-grid');
  for (const [title, buckets] of Object.entries(section.distributions)) {
    const panel = el('article', null, 'stats-panel'); panel.append(el('h2', title), createDistribution(buckets)); breakdowns.append(panel);
  }
  const definition = el('aside', null, 'stats-definition'); definition.append(el('strong', 'How these numbers are calculated'), document.createTextNode(section.definition));
  const tablePanel = el('article', null, 'stats-panel');
  tablePanel.append(el('h2', MAP_STATISTICS_KINDS.includes(section.kind) ? 'Map records created in this period' : section.kind === 'users' ? 'Registrations in this period' : section.kind === 'rescue' ? 'Rescue assignments in this period' : section.kind === 'false-sos' ? 'Confirmed false SOS in this period' : 'SOS in this period'), el('p', `${section.rowCount.toLocaleString()} records · latest first · times shown in UTC+7`, 'stats-muted'));
  const wrap = el('div', null, 'stats-table-wrap'), table = el('table', null, 'stats-table'), head = el('thead'), headRow = el('tr');
  const labels = [MAP_STATISTICS_KINDS.includes(section.kind) ? 'Name' : section.kind === 'rescue' ? 'Supporter' : section.kind === 'users' ? 'Full name' : 'Requested by', section.kind === 'users' ? 'Role' : MAP_STATISTICS_KINDS.includes(section.kind) ? 'Risk level' : 'Danger level', 'Status', MAP_STATISTICS_KINDS.includes(section.kind) ? 'Created' : section.kind === 'users' ? 'Registered' : section.kind === 'rescue' ? 'Assigned' : 'Triggered'];
  if (section.kind === 'users') labels.push('Credibility');
  if (section.kind === 'rescue') labels.push('Response time');
  for (const label of labels) { const th = el('th', label); th.scope = 'col'; headRow.append(th); } head.append(headRow);
  const body = el('tbody');
  for (const record of section.rows) {
    const row = el('tr'); row.append(el('td', record.name), el('td', record.category));
    const status = el('td'); status.append(el('span', record.status, 'stats-status')); row.append(status);
    row.append(el('td', new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Ho_Chi_Minh', dateStyle: 'medium', timeStyle: 'short' }).format(new Date(record.at))));
    if (section.kind === 'users') row.append(el('td', formatStatistic(record.points, 'points')));
    if (section.kind === 'rescue') row.append(el('td', formatStatistic(record.responseSeconds, 'seconds')));
    body.append(row);
  }
  if (!section.rows.length) { const cell = el('td', 'No records in this period.', 'stats-no-data'); cell.colSpan = labels.length; const row = el('tr'); row.append(cell); body.append(row); }
  table.append(head, body); wrap.append(table); tablePanel.append(wrap);
  const pagination = el('nav', null, 'stats-pagination'); pagination.setAttribute('aria-label', 'Statistics records');
  const previous = el('button', 'Previous'), next = el('button', 'Next'); previous.type = next.type = 'button';
  previous.disabled = section.page <= 1; next.disabled = section.page * section.pageSize >= section.rowCount;
  previous.addEventListener('click', () => changePage(section.page - 1)); next.addEventListener('click', () => changePage(section.page + 1));
  pagination.append(previous, el('span', `Page ${section.page} / ${Math.max(1, Math.ceil(section.rowCount / section.pageSize))}`), next); tablePanel.append(pagination);
  container.replaceChildren(metrics, trend, breakdowns, definition, tablePanel);
}
export async function mountStatistics(root = document) {
  const get = id => root.getElementById(id), page = get('statisticsPage'); if (!page) return;
  const content = get('statsContent'), message = get('statsMessage');
  try { await statisticsService.requireAccess(); } catch (error) {
    message.textContent = error.message; get('statsFilters').hidden = true; content.setAttribute('aria-busy', 'false');
    if (error.status === 401) window.location.replace(loginPage('STAFF')); return;
  }
  const params = new URLSearchParams(window.location.search || window.location.hash.slice(1));
  const kind = params.get('kind'), detail = page.dataset.mode === 'detail';
  if (detail) get('statsBack').hidden = false;
  let from = params.get('from') || addDays(vietnamToday(), -6), to = params.get('to') || vietnamToday(), currentPage = 1, sequence = 0, controller;
  const inputFrom = get('statsFrom'), inputTo = get('statsTo'); inputFrom.value = from; inputTo.value = to; inputFrom.max = inputTo.max = vietnamToday();
  function selectPeriod(value) { page.querySelectorAll('[data-period]').forEach(button => { const selected = button.dataset.period === String(value); button.classList.toggle('is-selected', selected); button.setAttribute('aria-pressed', String(selected)); }); }
  selectPeriod(from === addDays(vietnamToday(), -6) && to === vietnamToday() ? 7 : 'custom');
  async function load() {
    const selected = ++sequence; controller?.abort(); controller = new AbortController();
    message.textContent = ''; get('statsRetry').hidden = true; content.setAttribute('aria-busy', 'true'); content.replaceChildren(el('div', null, 'stats-loading'));
    try {
      const filters = { from, to, page: currentPage, pageSize: 20 }, options = { signal: controller.signal };
      const data = detail ? await statisticsService.detail(kind, filters, options) : await statisticsService.overview(filters, options);
      if (selected !== sequence) return;
      if (detail) {
        if (currentPage > 1 && !data.section.rows.length) { currentPage = Math.max(1, Math.ceil(data.section.rowCount / 20)); return load(); }
        get('statsTitle').textContent = data.section.title; get('statsSubtitle').textContent = data.section.description;
        renderStatisticsDetail(content, data, number => { currentPage = number; void load(); });
        get('statsBack').hidden = false; get('statsBack').href = `statistics.html#${new URLSearchParams({ from, to })}`;
      } else {
        // Keep the four existing sections usable even if the map endpoint fails.
        let sections = data.sections;
        try {
          const mapData = await statisticsService.mapOverview(filters, options);
          if (selected !== sequence) return;
          sections = [...sections, ...mapData.sections];
        } catch (error) {
          if (selected !== sequence || error.name === 'AbortError') return;
          if (error.status === 401 || error.status === 403) throw error;
          message.textContent = 'Map statistics could not be loaded. Existing statistics are shown. Try again to reload.';
          get('statsRetry').hidden = false;
        }
        renderStatisticsOverview(content, { ...data, sections });
      }
      get('statsPeriodLabel').textContent = `${data.range.from} → ${data.range.to} · Vietnam time (UTC+7)`;
      get('statsUpdated').textContent = `Updated ${new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit' }).format(new Date(data.range.generatedAt))}`;
      if (data.range.to === vietnamToday()) get('statsPeriodLabel').textContent += ' · today is incomplete';
      history.replaceState(null, '', `#${new URLSearchParams({ ...(detail ? { kind } : {}), from, to })}`);
    } catch (error) {
      if (selected !== sequence || error.name === 'AbortError') return;
      content.replaceChildren(); message.textContent = error.message || 'Could not load statistics. Please try again.'; get('statsRetry').hidden = false;
    } finally { if (selected === sequence) content.setAttribute('aria-busy', 'false'); }
  }
  function applyDates() { from = inputFrom.value; to = inputTo.value; currentPage = 1; void load(); }
  page.querySelectorAll('[data-period]').forEach(button => button.addEventListener('click', () => {
    const value = button.dataset.period; selectPeriod(value);
    if (value === 'custom') { inputFrom.focus(); return; }
    inputTo.value = vietnamToday(); inputFrom.value = addDays(inputTo.value, 1 - Number(value)); applyDates();
  }));
  inputFrom.addEventListener('input', () => selectPeriod('custom')); inputTo.addEventListener('input', () => selectPeriod('custom'));
  get('statsFilters').addEventListener('submit', event => { event.preventDefault(); applyDates(); });
  get('statsRefresh').addEventListener('click', () => void load()); get('statsRetry').addEventListener('click', () => void load());
  window.addEventListener('pagehide', () => { sequence++; controller?.abort(); }, { once: true });
  await load();
}
if (document.getElementById('statisticsPage')) void mountStatistics();
