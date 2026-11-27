import { subscribeReportUpdates } from '../realtime/reportUpdates.js';
export function penaltyDescription(p) {
  const parts = [];
  if (p.credibilityDeduction) parts.push(`up to ${p.credibilityDeduction} credibility points`);
  if (p.supportPointDeduction) parts.push(`up to ${p.supportPointDeduction} Supporter points`);
  if (p.isPermanentSuspension) parts.push('permanent account suspension');
  else if (p.suspensionMinutes) parts.push(`${p.suspensionMinutes} minutes account suspension`);
  return parts.join('; ') || 'No configured penalty';
}
import { renderReportDetailContent } from "../components/reportDetailContent.js";
import { reportService } from '../services/reportService.js';
import { loginPage } from '../services/authService.js';
const LABELS = { checkpoint: 'Checkpoint', dangerous_route: 'Dangerous route', danger_zone: 'Danger zone', sos: 'SOS', comment: 'Comment', app_user: 'User', staff: 'Staff' };
function node(tag, text, cls) { const el = document.createElement(tag); if (text != null) el.textContent = text; if (cls) el.className = cls; return el; }
function button(text, action, cls = 'btn-outline') { const el = node('button', text, cls); el.type = 'button'; el.addEventListener('click', action); return el; }
function date(value) { const d = new Date(value); return Number.isNaN(d.getTime()) ? '—' : d.toLocaleString(); }
function message(body, text, cols) { const row = node('tr'); const cell = node('td', text); cell.colSpan = cols; row.append(cell); body.replaceChildren(row); }
export function renderReportSubjects(body, items, open) {
  body.replaceChildren(); if (!items.length) { message(body, 'No pending reports found.', 5); return; }
  for (const item of items) {
    const row = node('tr');
    for (const text of [item.fullName, item.email || '—', item.role]) row.append(node('td', text));
    const countCell = node('td'); countCell.append(node('span', String(item.reportCount), 'report-count')); row.append(countCell);
    const action = node('td'); action.append(button('View reports', () => open(item))); row.append(action); body.append(row);
  }
}
export function renderSubjectReports(body, items, open) {
  body.replaceChildren(); if (!items.length) { message(body, 'No reports match this status.', 6); return; }
  for (const item of items) {
    const row = node('tr'); row.append(node('td', LABELS[item.targetType] || item.targetType));
    const reason = node('td', item.reason, 'report-reason-cell'); reason.title = item.reason; row.append(reason, node('td', item.reporterName));
    const status = node('td'); status.append(node('span', item.status === 'reviewing' ? 'pending' : item.status, `report-status report-status--${['pending', 'reviewing', 'valid', 'invalid'].includes(item.status) ? item.status : 'pending'}`));
    row.append(status, node('td', date(item.createdAt))); const action = node('td'); action.append(button('View detail', () => open(item.reportId))); row.append(action); body.append(row);
  }
}
export function reportTargetUrl(id, target) {
  if (!target.isAvailable || !['checkpoint', 'dangerous_route', 'danger_zone', 'comment', 'sos'].includes(target.type)) return null;
  if (target.type === 'sos' &&
      (!Number.isFinite(target.latitude) || Math.abs(target.latitude) > 90 ||
       !Number.isFinite(target.longitude) || Math.abs(target.longitude) > 180)) return null;
  const url = new URL('../../pages/map/map.html', import.meta.url);
  url.searchParams.set('reportId', id);
  url.hash = new URLSearchParams({ reportId: id }).toString();
  return url.href;
}
export function confirmReportStatus(current, next, penaltyNotice) {
  return new Promise(resolve => {
    const popup = node('dialog', null, 'account-promotion-dialog'); popup.setAttribute('aria-label', 'Confirm report status');
    popup.append(node('h2', 'Change report status'), node('p', `Are you sure you want to change this report from ${current} to ${next}?`));
    if (penaltyNotice) popup.append(node('p', penaltyNotice, 'account-promotion-dialog__hint'));
    const actions = node('div', null, 'account-promotion-dialog__actions'); let confirmed = false;
    const cancel = button('Cancel', () => popup.close());
    const confirm = button('Confirm', () => { confirmed = true; popup.close(); }, 'btn-primary');
    actions.append(cancel, confirm); popup.append(actions);
    popup.addEventListener('close', () => { popup.remove(); resolve(confirmed); }, { once: true });
    document.body.append(popup); popup.showModal(); cancel.focus();
  });
}
export function openReportDetail(id, onSaved = () => {}, { readOnly = false } = {}) {
  const dialog = node('dialog', null, 'report-detail-dialog'); dialog.setAttribute('aria-label', 'Report detail');
  const header = node('header', null, 'report-detail-header'); header.append(node('h2', 'Report detail'));
  const close = button('×', requestClose, 'report-detail-close'); close.setAttribute('aria-label', 'Close report detail'); header.append(close);
  const content = node('div', null, 'report-detail-content'); dialog.append(header, content);
  dialog.setAttribute('aria-modal', 'true');
  const previousFocus = document.activeElement;
  let busy = false, generation = 0, dirty = false, controller;
  let cleanups = [];
  const cleanup = () => { controller?.abort(); cleanups.splice(0).forEach(run => run()); };
  function requestClose() {
    if (busy || (dirty && !window.confirm('Discard unsaved staff note and review selections?'))) return;
    dialog.close();
  }
  dialog.addEventListener('cancel', e => { e.preventDefault(); requestClose(); });
  dialog.addEventListener('click', e => {
    if (e.target !== dialog) return;
    const rect = dialog.getBoundingClientRect();
    if (e.clientX < rect.left || e.clientX > rect.right || e.clientY < rect.top || e.clientY > rect.bottom) requestClose();
  });
  dialog.addEventListener('close', () => {
    generation++; cleanup(); dialog.remove();
    if (!document.querySelector('.report-detail-dialog[open]:not(.restore-review-dialog)')) document.body.classList.remove('report-modal-open');
    if (previousFocus?.isConnected) previousFocus.focus();
  }, { once: true });
  async function load() {
    cleanup(); dirty = false; controller = new AbortController();
    const signal = controller.signal;
    const current = ++generation; content.replaceChildren(node('p', 'Loading report…', 'report-block-loading'));
    try {
      const detail = await reportService.getDetail(id, { signal });
      if (current !== generation || !dialog.isConnected) return;
      const r = detail.report;
      content.replaceChildren();
      const sections = renderReportDetailContent(content, detail, {
        id, dialog, signal, live: () => current === generation && dialog.isConnected,
        onCleanup: run => cleanups.push(run),
        sosMapUrl: target => target.type === "sos" ? reportTargetUrl(id, target) : null,
      });
      let aiNote;
      if (detail.aiAnalysis) {
        const ai = detail.aiAnalysis;
        const recommendations = {
          confirm: 'AI suggests confirming the violation',
          review: 'Staff review recommended',
          reject: 'AI automatically rejected this report',
        };
        aiNote = node('section', null, 'report-ai-note');
        aiNote.append(node('h4', 'AI assessment'),
          node('p', recommendations[ai.recommendation] || 'Staff review recommended'),
          node('p', `Match score ${ai.matchScore}% · Confidence ${(ai.confidence * 100).toFixed(1)}%`),
          node('p', ai.explanation, 'report-detail-text'));
        if (ai.sufficientEvidence === false) {
          aiNote.append(node('p', 'AI did not receive enough evidence to conclude this report.', 'account-hint'));
        }
      } else if (['comment', 'checkpoint', 'dangerous_route', 'danger_zone', 'sos'].includes(detail.target.type) && r.status === 'pending') {
        aiNote = node('p', 'No Gemini assessment available. Review this report manually.', 'account-hint');
      }
      if (detail.penalty) {
        const p = detail.penalty;
        const suspension = p.appealStatus === "accepted" ? " Penalty reversed after appeal."
          : p.suspendedFrom ? ` Account suspension starts ${date(p.suspendedFrom)}${p.permanentSuspension ? " (permanent)" : ` and ends ${date(p.suspendedUntil)}`}.`
          : p.permanentSuspension ? " Account permanently suspended." : p.suspensionMinutes ? ` Account suspended until ${date(p.suspendedUntil)}.` : "";
        const text = p.skippedReason || (p.alreadyApplied ? 'This incident was already penalized. No additional points were deducted.'
          : `Credibility deducted: ${p.deductedPoints} points.${p.balanceAfter != null ? ' Balance after deduction: ' + p.balanceAfter + '.' : ''}` +
            (p.supportDeductedPoints ? ` Supporter points deducted: ${p.supportDeductedPoints}. Balance: ${p.supportBalanceAfter}.` : '') +
            suspension);
        sections.staff.append(node('p', text, 'report-penalty-summary'));
      }
      if (readOnly || !detail.allowedNextStatuses.length) {
        const staffNote = node('section', null, 'report-detail-card report-staff-note');
        staffNote.append(node('h3', 'Staff note'));
        if (aiNote) staffNote.append(aiNote);
        staffNote.append(node('p', r.reviewNote || 'No staff note recorded.', 'report-detail-text'));
        sections.staff.append(staffNote);
      }
      const error = node('p', null, 'report-detail-message'); error.setAttribute('role', 'status');
      const refresh = button('Refresh details', () => { if (!dirty || window.confirm('Discard unsaved staff note and refresh?')) void load(); }); refresh.hidden = true; sections.staff.append(error, refresh);
      if (!readOnly && detail.allowedNextStatuses.length) {
        const form = node('form', null, 'report-review-form'); form.append(node('h3', 'Staff note'));
        if (aiNote) form.append(aiNote);
        const noteLabel = node('label', 'Review note'); const note = node('textarea'); note.maxLength = 1000; note.rows = 3; note.placeholder = 'Enter review note…'; note.value = r.status === 'invalid' ? '' : r.reviewNote || ''; noteLabel.append(note);
        const hint = node('p', detail.allowedNextStatuses.includes('pending')
          ? 'Reopen this report for staff review.'
          : 'A review note is required for Valid or Invalid.', 'account-hint');
        let behaviorSelect, penaltySelect, penalties = [], penaltyLoading = false;
        const penaltyInfo = node('p', '', 'account-hint');
        const needsPenalty = detail.canDeductCredibility && detail.allowedNextStatuses.includes('valid');
        if (needsPenalty) {
          const behaviorLabel = node('label', 'Violation behavior'); behaviorSelect = node('select'); behaviorSelect.className = 'report-behavior-select'; behaviorSelect.disabled = true; behaviorLabel.append(behaviorSelect);
          const penaltyLabel = node('label', 'Penalty'); penaltySelect = node('select'); penaltySelect.disabled = true; penaltySelect.append(new Option('Select a violation behavior first', '')); penaltyLabel.append(penaltySelect);
          let behaviors = [], behaviorLoading = false, behaviorSequence = 0, penaltySequence = 0;
          let behaviorFailed = false, retryAt = 0, retryTimer;
          const live = () => current === generation && dialog.isConnected && form.isConnected;
          const retryPenalty = button('Retry loading options', () => {
            if (busy || behaviorLoading || penaltyLoading || Date.now() < retryAt) return;
            if (behaviorFailed || !behaviors.length) void loadBehaviors();
            else if (behaviorSelect.value) void loadPenalties();
            else penaltyInfo.textContent = 'Select a violation behavior first.';
          });
          retryPenalty.hidden = true;
          function updateRetry() {
            const seconds = Math.max(0, Math.ceil((retryAt - Date.now()) / 1000));
            retryPenalty.disabled = busy || behaviorLoading || penaltyLoading || seconds > 0;
            retryPenalty.textContent = seconds ? 'Retry in ' + seconds + 's'
              : behaviorLoading || penaltyLoading ? 'Loading options…'
              : behaviorFailed || !behaviors.length ? 'Retry violation behaviors' : 'Retry loading options';
          }
          function catalogError(e, kind) {
            retryPenalty.hidden = false;
            if (e.status === 401) { window.location.assign(loginPage('STAFF')); return 'Please sign in again.'; }
            if (e.status === 429) {
              retryAt = Date.now() + Math.max(1, e.retryAfter || 5) * 1000;
              window.clearInterval(retryTimer);
              retryTimer = window.setInterval(() => {
                if (!live() || Date.now() >= retryAt) window.clearInterval(retryTimer);
                if (live()) updateRetry();
              }, 250);
              return 'Too many requests. Please wait before retrying.';
            }
            if (e.status === 403) return 'You do not have permission to load ' + kind + '.';
            if (e.status === 400) return e.message || 'Invalid catalog request parameters.';
            if (e.status === 404) return 'The requested ' + kind + ' could not be found.';
            if (e.status >= 500) return 'The server is temporarily unavailable. Please retry.';
            return kind === 'penalties' ? 'Unable to load penalties. Please retry.' : 'Unable to load violation behaviors.';
          }
          function resetPenalties(text = 'Select a violation behavior first') {
            penaltySequence++; penaltyLoading = false; penalties = [];
            penaltySelect.disabled = true; penaltySelect.replaceChildren(new Option(text, ''));
          }
          async function loadPenalties() {
            const selected = behaviorSelect.value;
            if (!behaviors.some(item => item.behaviorId === selected)) { resetPenalties(); updateRetry(); return; }
            const request = ++penaltySequence;
            penaltyLoading = true; penalties = []; penaltySelect.disabled = true;
            penaltySelect.replaceChildren(new Option('Loading penalties…', '')); penaltyInfo.textContent = ''; updateRetry();
            try {
              const items = await reportService.getPenalties(selected);
              if (!live() || request !== penaltySequence || selected !== behaviorSelect.value) return;
              retryPenalty.hidden = true; penalties = items; penaltySelect.replaceChildren(new Option('Select a penalty', ''));
              for (const item of items) penaltySelect.append(new Option(item.penaltyName + ' (' + penaltyDescription(item) + ')', item.penaltyId));
              if (!items.length) penaltySelect.replaceChildren(new Option('No penalties available for this violation behavior.', ''));
              penaltySelect.disabled = !items.length;
              penaltyInfo.textContent = items.length ? 'Select the configured penalty. Points cannot be entered manually.' : 'No penalties available for this violation behavior.';
            } catch (e) {
              if (!live() || request !== penaltySequence || selected !== behaviorSelect.value) return;
              penaltySelect.replaceChildren(new Option('Unable to load penalties', ''));
              penaltyInfo.textContent = catalogError(e, 'penalties');
            } finally {
              if (live() && request === penaltySequence) { penaltyLoading = false; updateRetry(); }
            }
          }
          async function loadBehaviors() {
            if (behaviorLoading || penaltyLoading || Date.now() < retryAt) return;
            const request = ++behaviorSequence;
            behaviorLoading = true; behaviorFailed = false; behaviors = [];
            behaviorSelect.disabled = true; resetPenalties(); penaltyInfo.textContent = '';
            behaviorSelect.replaceChildren(new Option('Loading violation behaviors…', '')); updateRetry();
            try {
              const items = await reportService.getBehaviors();
              if (!live() || request !== behaviorSequence) return;
              behaviors = items;
              behaviorSelect.replaceChildren(new Option(items.length ? 'Select violation behavior' : 'No active violation behaviors available.', ''));
              for (const item of items) behaviorSelect.append(new Option(item.behaviorName, item.behaviorId));
              if (detail.reportedBehaviorId) {
                behaviorSelect.value = detail.reportedBehaviorId;
                if (!behaviorSelect.value) { penaltyInfo.textContent = 'The recorded behavior is not active. A penalty cannot be applied until it is available.'; return; }
                await loadPenalties();
              } else {
                behaviorSelect.disabled = !items.length;
                penaltyInfo.textContent = items.length ? 'Select a violation behavior above to enable the Penalty dropdown.' : 'No active violation behaviors available.';
              }
            } catch (e) {
              if (!live() || request !== behaviorSequence) return;
              behaviorFailed = true;
              behaviorSelect.replaceChildren(new Option('Unable to load violation behaviors', ''));
              penaltyInfo.textContent = catalogError(e, 'violation behaviors');
            } finally {
              if (live() && request === behaviorSequence) { behaviorLoading = false; updateRetry(); }
            }
          }
          cleanups.push(() => {
            behaviorSequence++; penaltySequence++; window.clearInterval(retryTimer);
          });
          behaviorSelect.addEventListener('change', () => {
            resetPenalties();
            if (Date.now() < retryAt) { penaltyInfo.textContent = 'Please wait before loading more options.'; updateRetry(); return; }
            if (behaviorSelect.value) void loadPenalties();
            else { penaltyInfo.textContent = 'Select a violation behavior above to enable the Penalty dropdown.'; updateRetry(); }
          });
          penaltySelect.addEventListener('change', () => {
            const p = penalties.find(p => p.penaltyId === penaltySelect.value);
            penaltyInfo.textContent = p ? penaltyDescription(p) : 'Select a penalty.';
          });
          const options = node('div', null, 'report-penalty-options'); options.append(behaviorLabel, penaltyLabel);
          form.append(options, penaltyInfo, retryPenalty); void loadBehaviors();
        } else if (detail.allowedNextStatuses.includes('valid')) form.append(node('p', 'This target has no user credibility score. No points will be deducted.', 'account-hint'));
        const actions = node('div', null, 'report-status-actions');
        const labels = { valid: 'Mark as valid', invalid: 'Mark as invalid', pending: 'Return to pending review' };
        const buttons = [];
        for (const next of detail.allowedNextStatuses.filter(status => Object.hasOwn(labels, status))) {
          const change = button(labels[next], async () => {
            if (busy || form.dataset.conflict === 'true') return;
            note.required = ['valid', 'invalid'].includes(next);
            note.setCustomValidity(note.required && !note.value.trim() ? 'Enter a review note before concluding this report.' : '');
            if (next === 'valid' && needsPenalty && (penaltyLoading || !behaviorSelect.value || !penaltySelect.value || !penalties.some(p => p.penaltyId === penaltySelect.value))) {
              error.textContent = 'Select a violation behavior and an active penalty before marking this report as Valid.'; return;
            }
            if (!form.reportValidity()) return;
            busy = true; form.inert = true; error.textContent = ''; close.disabled = true; buttons.forEach(b => b.disabled = true); note.disabled = true;
            let saved = false;
            try {
              const selected = penalties.find(p => p.penaltyId === penaltySelect?.value);
              const enforcement = next === 'valid' && needsPenalty ? { behaviorId: behaviorSelect.value, penaltyId: penaltySelect.value, expectedCredibilityDeduction: selected.credibilityDeduction } : undefined;
              const notice = next === 'valid' && selected ? `This action applies the configured penalty once for this incident: ${penaltyDescription(selected)}.` : undefined;
              if (!await confirmReportStatus(r.status, next, notice)) return;
              if (next === 'valid' && needsPenalty) await reportService.updateStatus(r, next, note.value, enforcement);
              else await reportService.updateStatus(r, next, note.value);
              saved = true;
            } catch (e) {
              error.textContent = e.status === 409 ? 'This report has changed. Refresh details before continuing.' : e.message || 'Could not update report status.';
              if (e.status === 409) { form.dataset.conflict = 'true'; refresh.hidden = false; }
            } finally {
              busy = false; form.inert = false; close.disabled = false; buttons.forEach(b => b.disabled = form.dataset.conflict === 'true'); note.disabled = false;
            }
            if (saved) { void onSaved(); await load(); }
          }, `account-role-switch report-status-switch report-status-switch--${next}`);
          const track = node('span', null, 'account-role-switch__track'); track.setAttribute('aria-hidden', 'true');
          change.prepend(track); change.dataset.nextStatus = next; buttons.push(change); actions.append(change);
        }
        note.addEventListener('input', () => { note.setCustomValidity(''); dirty = true; });
        form.addEventListener('change', () => { dirty = true; });
        form.addEventListener('submit', event => event.preventDefault());
        form.append(noteLabel, hint, actions); sections.staff.append(form);
      } else if (!readOnly) sections.staff.append(node('p', ['valid', 'invalid'].includes(r.status) ? 'This report has been concluded.' : 'Your role cannot process this report type.', 'account-hint'));
      const history = node('ol', null, 'report-history report-history-timeline');
      const entries = [...detail.history].sort((a, b) => new Date(a.createdAt) - new Date(b.createdAt));
      const phases = [
        { label: 'Pending', items: entries.some(item => item.status === 'pending') ? entries.filter(item => item.status === 'pending') : [{ status: 'pending', createdAt: r.createdAt }] },
        
        { label: 'Completed', items: entries.filter(item => ['valid', 'invalid'].includes(item.status)) },
      ];
      phases[0].items.push(...entries.filter(item => item.status === 'reviewing'));
      const currentPhase = ['valid', 'invalid'].includes(r.status) ? 1 : 0;
      for (const [index, phase] of phases.entries()) {
        const step = node('li', null, 'report-history-step');
        if (index === currentPhase) step.classList.add('is-current');
        const toggle = button(phase.label, () => {
          const expanded = toggle.getAttribute('aria-expanded') === 'true';
          toggle.setAttribute('aria-expanded', String(!expanded)); panel.hidden = expanded;
        }, 'report-phase-button');
        if (index === currentPhase) toggle.setAttribute('aria-current', 'step');
        const panel = node('div', null, 'report-phase-detail'); panel.id = `report-phase-${id}-${index}`;
        toggle.setAttribute('aria-controls', panel.id); toggle.setAttribute('aria-expanded', 'true');
        for (const item of phase.items) {
          const entry = node('div');
          if (index === 1) entry.append(node('strong', item.status === 'valid' ? 'Valid' : 'Invalid'));
          entry.append(node('time', date(item.createdAt)));
          if (item.reviewerStaffId) entry.append(node('span', item.reviewerStaffId === r.reviewedByStaffId && detail.reviewerName ? `By: ${detail.reviewerName}` : `Reviewer: ${item.reviewerStaffId}`));
          if (item.reviewNote) entry.append(node('p', item.reviewNote));
          panel.append(entry);
        }
        if (!phase.items.length) panel.append(node('p', 'No recorded activity.', 'account-hint'));
        step.append(toggle, panel); history.append(step);
      }
      // Preserve any audit entries outside the three display phases.
      for (const item of entries.filter(item => !['pending', 'reviewing', 'valid', 'invalid'].includes(item.status))) {
        sections.history.append(node('p', `${date(item.createdAt)} · ${item.status}${item.reviewNote ? ' · ' + item.reviewNote : ''}`, 'account-hint'));
      }
      sections.history.append(history);
    } catch (e) {
      if (current !== generation || !dialog.isConnected) return;
      const failure = node('p', e.message || 'Could not load report detail.', 'report-detail-message'); failure.setAttribute('role', 'alert');
      content.replaceChildren(failure, button('Retry', load));
    }
  }
  document.body.append(dialog); document.body.classList.add('report-modal-open'); dialog.showModal(); close.focus(); void load(); return dialog;
}
export async function mountReportManagement(root = document) {
  const get = id => root.getElementById(id), alert = get('reportPageMessage');
  try { await reportService.requireAccess(); } catch (e) {
    alert.textContent = e.message; get('reportSubjects').hidden = true;
    if (e.status === 401) window.location.assign(loginPage('STAFF')); return;
  }
  let subject = null, subjectsPage = 1, reportsPage = 1, subjectTotal = 0, reportTotal = 0, subjectSequence = 0, reportSequence = 0;
  let subjectsController, reportsController, reportView = 'active';
  const pageSize = 20;
  let appliedSearch = '', appliedRole = '', appliedStatus = 'active';
  const stopRealtime = subscribeReportUpdates(async () => {
    await Promise.all([loadSubjects(true), loadReports(true)]);
  }, root);
  root.addEventListener?.('sos:logout', dispose, { once: true });
  function dispose() {
    stopRealtime(); subjectSequence++; reportSequence++; subjectsController?.abort(); reportsController?.abort();
  }
  function paginate(prefix, page, total) {
    get(prefix + 'Previous').disabled = page <= 1; get(prefix + 'Next').disabled = page * pageSize >= total;
    get(prefix + 'Info').textContent = `Page ${page} / ${Math.max(1, Math.ceil(total / pageSize))} · ${total} ${prefix === 'subjects' ? 'accounts' : 'reports'}`;
  }
  async function loadSubjects(background = false) {
    const current = ++subjectSequence; subjectsController?.abort(); subjectsController = new AbortController();
    message(get('reportSubjectsBody'), 'Loading report counts…', 5); alert.textContent = '';
    get('subjectsPrevious').disabled = true; get('subjectsNext').disabled = true;
    try {
      const result = await reportService.getSubjects({ search: appliedSearch, role: appliedRole, page: subjectsPage, pageSize, view: reportView }, { signal: subjectsController.signal });
      if (current !== subjectSequence) return; subjectTotal = result.totalCount;
      if (subjectsPage > 1 && !result.items.length) { subjectsPage = Math.max(1, Math.ceil(subjectTotal / pageSize)); return loadSubjects(background); }
      renderReportSubjects(get('reportSubjectsBody'), result.items, openSubject); paginate('subjects', subjectsPage, subjectTotal);
    } catch (e) { if (current !== subjectSequence || e.name === 'AbortError') return; if (e.status === 401 || e.status === 403) dispose(); message(get('reportSubjectsBody'), e.message || 'Could not load reports. Press Search to retry.', 5); }
  }
  async function loadReports(background = false) {
    if (!subject) return;
    const current = ++reportSequence, selected = subject; reportsController?.abort(); reportsController = new AbortController();
    message(get('subjectReportsBody'), 'Loading reports…', 6); get('reportsPrevious').disabled = true; get('reportsNext').disabled = true;
    try {
      const result = await reportService.getSubjectReports(selected.accountType, selected.subjectId, { status: appliedStatus, page: reportsPage, pageSize }, { signal: reportsController.signal });
      if (current !== reportSequence) return; reportTotal = result.totalCount;
      if (reportsPage > 1 && !result.items.length) { reportsPage = Math.max(1, Math.ceil(reportTotal / pageSize)); return loadReports(background); }
      renderSubjectReports(get('subjectReportsBody'), result.items, id => openReportDetail(id, async () => { await Promise.all([loadSubjects(), loadReports()]); })); paginate('reports', reportsPage, reportTotal);
    } catch (e) { if (current !== reportSequence || e.name === 'AbortError') return; if (e.status === 401 || e.status === 403) dispose(); message(get('subjectReportsBody'), e.message || 'Could not load reports. Press Refresh to retry.', 6); }
  }
  function openSubject(item) {
    subject = item; reportsPage = 1; get('subjectReportStatus').value = reportView; appliedStatus = reportView;
    get('reportSubjects').hidden = true; get('subjectReports').hidden = false; get('subjectHeading').textContent = `${item.fullName} · ${item.role}`; void loadReports();
  }
  get('backToSubjects').addEventListener('click', () => { subject = null; reportSequence++; reportsController?.abort(); get('subjectReports').hidden = true; get('reportSubjects').hidden = false; void loadSubjects(); });
  get('reportFilters').addEventListener('submit', e => { e.preventDefault(); appliedSearch = get('reportSearch').value.trim(); appliedRole = get('reportRole').value; subjectsPage = 1; void loadSubjects(); });
  get('reportRole').addEventListener('change', () => { appliedRole = get('reportRole').value; subjectsPage = 1; void loadSubjects(); });
  for (const [id, view] of [['activeReportsTab', 'active'], ['validReportsTab', 'reviewed']]) {
    get(id).addEventListener('click', () => {
      if (reportView === view) return;
      reportView = view; subjectsPage = 1;
      get('reportViewTabs').setAttribute('data-active-tab', view === 'reviewed' ? 'staff' : 'user');
      for (const [tabId, tabView] of [['activeReportsTab', 'active'], ['validReportsTab', 'reviewed']]) {
        get(tabId).classList.toggle('active', tabView === view); get(tabId).setAttribute('aria-selected', String(tabView === view)); get(tabId).tabIndex = tabView === view ? 0 : -1;
      }
      get('reportViewHint').textContent = view === 'active'
        ? 'All pending reports appear here. Counts are ranked from highest to lowest.'
        : 'Reviewed reports include both Valid and Invalid decisions, grouped by the reported account.';
      void loadSubjects();
    });
  }
  get('reportViewTabs').addEventListener('keydown', event => {
    if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
    event.preventDefault();
    const tab = get(event.key === 'ArrowLeft' || event.key === 'Home' ? 'activeReportsTab' : 'validReportsTab');
    tab.focus(); tab.click();
  });
  get('subjectReportFilters').addEventListener('submit', e => { e.preventDefault(); appliedStatus = get('subjectReportStatus').value; reportsPage = 1; void loadReports(); });
  for (const [prefix, load] of [['subjects', loadSubjects], ['reports', loadReports]]) {
    get(prefix + 'Previous').addEventListener('click', () => { if (prefix === 'subjects') { if (subjectsPage <= 1) return; subjectsPage--; } else { if (reportsPage <= 1) return; reportsPage--; } void load(); });
    get(prefix + 'Next').addEventListener('click', () => { if (prefix === 'subjects') { if (subjectsPage * pageSize >= subjectTotal) return; subjectsPage++; } else { if (reportsPage * pageSize >= reportTotal) return; reportsPage++; } void load(); });
  }
  window.addEventListener('pagehide', dispose, { once: true });
  await loadSubjects();
}
if (document.getElementById('reportManagement')) void mountReportManagement();
