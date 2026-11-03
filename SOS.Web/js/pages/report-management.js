import { openMiniProfile } from "../components/sosUserProfile.js";
import { reportService } from '../services/reportService.js';
import { loginPage } from '../services/authService.js';
const LABELS = { checkpoint: 'Checkpoint', dangerous_route: 'Dangerous route', danger_zone: 'Danger zone', sos: 'SOS', comment: 'Comment', app_user: 'User', staff: 'Staff' };
function node(tag, text, cls) { const el = document.createElement(tag); if (text != null) el.textContent = text; if (cls) el.className = cls; return el; }
function button(text, action, cls = 'btn-outline') { const el = node('button', text, cls); el.type = 'button'; el.addEventListener('click', action); return el; }
function date(value) { const d = new Date(value); return Number.isNaN(d.getTime()) ? '—' : d.toLocaleString(); }
function message(body, text, cols) { const row = node('tr'); const cell = node('td', text); cell.colSpan = cols; row.append(cell); body.replaceChildren(row); }
export function renderReportSubjects(body, items, open) {
  body.replaceChildren(); if (!items.length) { message(body, 'No pending or reviewing reports found.', 8); return; }
  for (const item of items) {
    const row = node('tr');
    for (const text of [item.code, item.fullName, item.email || '—', item.role]) row.append(node('td', text));
    const countCell = node('td'); countCell.append(node('span', String(item.reportCount), 'report-count')); row.append(countCell);
    row.append(node('td', String(item.pendingCount)), node('td', String(item.reviewingCount)));
    const action = node('td'); action.append(button('View reports', () => open(item))); row.append(action); body.append(row);
  }
}
export function renderSubjectReports(body, items, open) {
  body.replaceChildren(); if (!items.length) { message(body, 'No reports match this status.', 6); return; }
  for (const item of items) {
    const row = node('tr'); row.append(node('td', LABELS[item.targetType] || item.targetType));
    const reason = node('td', item.reason, 'report-reason-cell'); reason.title = item.reason; row.append(reason, node('td', item.reporterName));
    const status = node('td'); status.append(node('span', item.status, `report-status report-status--${['pending', 'reviewing', 'valid', 'invalid'].includes(item.status) ? item.status : 'pending'}`));
    row.append(status, node('td', date(item.createdAt))); const action = node('td'); action.append(button('View detail', () => open(item.reportId))); row.append(action); body.append(row);
  }
}
export function openReportDetail(id, onSaved = () => {}) {
  const dialog = node('dialog', null, 'report-detail-dialog'); dialog.setAttribute('aria-label', 'Report detail');
  const header = node('header', null, 'report-detail-header'); header.append(node('h2', 'Report detail'));
  const close = button('×', () => dialog.close(), 'report-detail-close'); close.setAttribute('aria-label', 'Close report detail'); header.append(close);
  const content = node('div', null, 'report-detail-content'); dialog.append(header, content);
  let busy = false, generation = 0;
  dialog.addEventListener('cancel', e => { if (busy) e.preventDefault(); });
  dialog.addEventListener('close', () => { generation++; dialog.remove(); }, { once: true });
  async function load() {
    const current = ++generation; content.replaceChildren(node('p', 'Loading report…'));
    try {
      const detail = await reportService.getDetail(id);
      if (current !== generation || !dialog.isConnected) return;
      const r = detail.report, target = detail.target;
      content.replaceChildren();
      const facts = node('dl', null, 'report-detail-facts');
      for (const [label, value] of [['Target', LABELS[r.targetType] || r.targetType], ['Target name', target.name || '—'], ['Status', r.status], ['Reported by', r.reporterName], ['Created', date(r.createdAt)], ['Reviewed by', detail.reviewerName || '—'], ['Reviewed at', r.reviewedAt ? date(r.reviewedAt) : '—']]) {
        const cell = node('dd', value);
        const participant = label === 'Reported by' && r.reporterUserId ? 'reporter'
          : label === 'Reviewed by' && r.reviewedByStaffId ? 'reviewer' : null;
        if (participant) {
          const trigger = button(value || 'View profile', () => {
            void openMiniProfile(() => reportService.getParticipantProfile(id, participant), trigger);
          }, 'report-profile-trigger');
          trigger.setAttribute('aria-label', `View profile of ${value || participant}`);
          cell.replaceChildren(trigger);
        }
        facts.append(node('dt', label), cell);
      }
      content.append(facts, node('h3', 'Reason'), node('p', r.reason, 'report-detail-text'));
      if (target.content) content.append(node('h3', 'Reported content'), node('p', target.content, 'report-detail-text'));
      if (!target.isAvailable) content.append(node('p', 'This target is no longer available.', 'account-hint'));
      if (detail.imageUrl) {
        let url; try { url = new URL(detail.imageUrl); } catch { /* Do not render an invalid URL. */ }
        if (url?.protocol === 'https:') {
          const image = node('img', null, 'report-detail-image'); image.src = url.href; image.alt = 'Report photo'; image.loading = 'lazy';
          image.addEventListener('error', () => { image.replaceWith(node('p', 'Report photo could not be loaded.', 'account-hint')); }, { once: true });
          content.append(node('h3', 'Photo'), image);
        }
      }
      if (r.reviewNote) content.append(node('h3', 'Review note'), node('p', r.reviewNote, 'report-detail-text'));
      const error = node('p', null, 'report-detail-message'); error.setAttribute('role', 'status');
      const reload = button('Reload report', load); content.append(error);
      if (detail.allowedNextStatuses.length) {
        const form = node('form', null, 'report-review-form'); form.append(node('h3', 'Update report status'));
        const statusLabel = node('label', 'Next status'); const select = node('select'); select.required = true;
        select.append(new Option('Select a status', '')); for (const status of detail.allowedNextStatuses) select.append(new Option(status, status)); statusLabel.append(select);
        const noteLabel = node('label', 'Review note'); const note = node('textarea'); note.maxLength = 1000; note.rows = 3; noteLabel.append(note);
        const hint = node('p', 'A review note is required for Valid or Invalid.', 'account-hint');
        select.addEventListener('change', () => { note.required = ['valid', 'invalid'].includes(select.value); });
        const submit = node('button', 'Save status', 'btn-primary'); submit.type = 'submit';
        form.append(statusLabel, noteLabel, hint, submit);
        form.addEventListener('submit', async event => {
          event.preventDefault(); if (busy) return;
          busy = true; close.disabled = true; submit.disabled = true; select.disabled = true; note.disabled = true; reload.disabled = true; error.textContent = '';
          let saved = false;
          try { await reportService.updateStatus(r, select.value, note.value); saved = true; }
          catch (e) { error.textContent = e.status === 409 ? 'This report has changed. Reload the report before continuing.' : e.message || 'Could not update report status.'; if (e.status === 409) form.dataset.conflict = 'true'; }
          finally { busy = false; close.disabled = false; submit.disabled = form.dataset.conflict === 'true'; select.disabled = false; note.disabled = false; reload.disabled = false; }
          if (saved) { void onSaved(); await load(); }
        }); content.append(form);
      } else content.append(node('p', 'This report has been concluded.', 'account-hint'));
      content.append(reload, node('h3', 'Status history'));
      const history = node('ol', null, 'report-history');
      for (const item of detail.history) history.append(node('li', `${date(item.createdAt)} · ${item.previousStatus ? item.previousStatus + ' → ' : ''}${item.status}${item.reviewNote ? ' · ' + item.reviewNote : ''}`));
      content.append(history.childElementCount ? history : node('p', 'No status changes recorded.', 'account-hint'));
    } catch (e) {
      if (current !== generation || !dialog.isConnected) return;
      content.replaceChildren(node('p', e.message || 'Could not load report detail.'), button('Retry', load));
    }
  }
  document.body.append(dialog); dialog.showModal(); void load(); return dialog;
}
export async function mountReportManagement(root = document) {
  const get = id => root.getElementById(id), alert = get('reportPageMessage');
  try { await reportService.requireAdmin(); } catch (e) {
    alert.textContent = e.message; get('reportSubjects').hidden = true;
    if (e.status === 401) window.location.assign(loginPage('STAFF')); return;
  }
  let subject = null, subjectsPage = 1, reportsPage = 1, subjectTotal = 0, reportTotal = 0, subjectSequence = 0, reportSequence = 0;
  let subjectsController, reportsController;
  const pageSize = 20;
  function paginate(prefix, page, total) {
    get(prefix + 'Previous').disabled = page <= 1; get(prefix + 'Next').disabled = page * pageSize >= total;
    get(prefix + 'Info').textContent = `Page ${page} / ${Math.max(1, Math.ceil(total / pageSize))} · ${total} ${prefix === 'subjects' ? 'accounts' : 'reports'}`;
  }
  async function loadSubjects() {
    const current = ++subjectSequence; subjectsController?.abort(); subjectsController = new AbortController();
    message(get('reportSubjectsBody'), 'Loading report counts…', 8); alert.textContent = '';
    get('subjectsPrevious').disabled = true; get('subjectsNext').disabled = true;
    try {
      const result = await reportService.getSubjects({ search: get('reportSearch').value.trim(), role: get('reportRole').value, page: subjectsPage, pageSize }, { signal: subjectsController.signal });
      if (current !== subjectSequence) return; subjectTotal = result.totalCount;
      if (subjectsPage > 1 && !result.items.length) { subjectsPage = Math.max(1, Math.ceil(subjectTotal / pageSize)); return loadSubjects(); }
      renderReportSubjects(get('reportSubjectsBody'), result.items, openSubject); paginate('subjects', subjectsPage, subjectTotal);
    } catch (e) { if (current !== subjectSequence || e.name === 'AbortError') return; message(get('reportSubjectsBody'), e.message || 'Could not load reports. Press Search to retry.', 8); }
  }
  async function loadReports() {
    if (!subject) return;
    const current = ++reportSequence, selected = subject; reportsController?.abort(); reportsController = new AbortController();
    message(get('subjectReportsBody'), 'Loading reports…', 6); get('reportsPrevious').disabled = true; get('reportsNext').disabled = true;
    try {
      const result = await reportService.getSubjectReports(selected.accountType, selected.subjectId, { status: get('subjectReportStatus').value, page: reportsPage, pageSize }, { signal: reportsController.signal });
      if (current !== reportSequence) return; reportTotal = result.totalCount;
      if (reportsPage > 1 && !result.items.length) { reportsPage = Math.max(1, Math.ceil(reportTotal / pageSize)); return loadReports(); }
      renderSubjectReports(get('subjectReportsBody'), result.items, id => openReportDetail(id, async () => { await Promise.all([loadSubjects(), loadReports()]); })); paginate('reports', reportsPage, reportTotal);
    } catch (e) { if (current !== reportSequence || e.name === 'AbortError') return; message(get('subjectReportsBody'), e.message || 'Could not load reports. Press Refresh to retry.', 6); }
  }
  function openSubject(item) {
    subject = item; reportsPage = 1; get('subjectReportStatus').value = 'active';
    get('reportSubjects').hidden = true; get('subjectReports').hidden = false; get('subjectHeading').textContent = `${item.fullName} · ${item.role}`; void loadReports();
  }
  get('backToSubjects').addEventListener('click', () => { subject = null; reportSequence++; reportsController?.abort(); get('subjectReports').hidden = true; get('reportSubjects').hidden = false; void loadSubjects(); });
  get('reportFilters').addEventListener('submit', e => { e.preventDefault(); subjectsPage = 1; void loadSubjects(); });
  get('subjectReportFilters').addEventListener('submit', e => { e.preventDefault(); reportsPage = 1; void loadReports(); });
  for (const [prefix, load] of [['subjects', loadSubjects], ['reports', loadReports]]) {
    get(prefix + 'Previous').addEventListener('click', () => { if (prefix === 'subjects') { if (subjectsPage <= 1) return; subjectsPage--; } else { if (reportsPage <= 1) return; reportsPage--; } void load(); });
    get(prefix + 'Next').addEventListener('click', () => { if (prefix === 'subjects') { if (subjectsPage * pageSize >= subjectTotal) return; subjectsPage++; } else { if (reportsPage * pageSize >= reportTotal) return; reportsPage++; } void load(); });
  }
  window.addEventListener('pagehide', () => { subjectSequence++; reportSequence++; subjectsController?.abort(); reportsController?.abort(); }, { once: true });
  await loadSubjects();
}
if (document.getElementById('reportManagement')) void mountReportManagement();
