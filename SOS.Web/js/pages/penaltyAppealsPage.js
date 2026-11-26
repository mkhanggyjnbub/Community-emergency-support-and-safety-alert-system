import { reportService } from '../services/reportService.js';
import { penaltyAppealService } from '../services/penaltyAppealService.js';
import { openReportDetail } from './report-management.js';

const get = id => document.getElementById(id);
const date = value => value ? new Date(value).toLocaleString() : '—';
const scopeLabel = { account: 'Account suspension', supporter: 'Supporter suspension', points: 'Points' };
const status = get('appealStatus');
const filters = get('appealFilters');
const rows = get('appealRows');
const dialog = get('appealDialog');
const details = get('appealDetails');
const reviewForm = get('appealReview');
const feedback = get('appealFeedback');
const report = get('appealOriginalReport');
const close = get('appealClose');
const previous = get('appealPrevious');
const next = get('appealNext');
let page = 1;
let applied = { status: 'pending' };
let current = null;
let sequence = 0;
let busy = false;
let reportDialog = null;

async function load() {
  const version = ++sequence;
  status.textContent = 'Loading appeals…';
  rows.replaceChildren();
  previous.disabled = next.disabled = true;
  try {
    const data = await penaltyAppealService.list({ ...applied, page });
    if (version !== sequence) return;
    const totalPages = Math.max(1, Math.ceil(data.totalItems / data.pageSize));
    if (page > totalPages) {
      page = totalPages;
      await load();
      return;
    }
    for (const item of data.items) {
      const row = rows.insertRow();
      for (const text of [item.userName, item.violation, item.severity, scopeLabel[item.scope],
        item.status, date(item.submittedAt), date(item.appealDeadline), date(item.reviewedAt)])
        row.insertCell().textContent = text ?? '—';
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'btn-outline';
      button.textContent = item.status === 'pending' ? 'Review' : 'View';
      button.addEventListener('click', () => open(item.violationRecordId));
      row.insertCell().append(button);
    }
    previous.disabled = page === 1;
    next.disabled = page >= totalPages;
    get('appealPage').textContent = `Page ${page} of ${totalPages}`;
    status.textContent = data.totalItems ? '' : 'No appeals found.';
  } catch (error) {
    if (version === sequence) status.textContent = error.message;
  }
}

function updateImpact() {
  get('appealReviewImpact').textContent = reviewForm.elements.decision.value === 'accepted'
    ? 'The related penalty will be reversed and eligible deducted points will be restored.'
    : current?.scope === 'account'
      ? 'The account suspension will begin immediately for the original duration.'
      : 'The original penalty stays in effect without restarting its duration.';
}

let detailVersion = 0;
async function open(id) {
  const version = ++detailVersion;
  current = null;
  details.replaceChildren();
  reviewForm.hidden = report.hidden = true;
  feedback.textContent = 'Loading appeal…';
  if (!dialog.open) dialog.showModal();
  try {
    const item = await penaltyAppealService.detail(id);
    if (version !== detailVersion || !dialog.open) return;
    current = item;
    for (const [label, value] of [
      ['Decision ID', item.violationRecordId], ['Report ID', item.reportId], ['Account', item.userName],
      ['Violation', item.violation], ['Description', item.description], ['Severity', item.severity],
      ['Credibility points deducted', item.deductedPoints], ['Support Points deducted', item.deductedSupportPoints],
      ['Scope', scopeLabel[item.scope]], ['Duration', item.permanent ? 'Permanent' : `${item.durationMinutes} minutes`],
      ['Issued', date(item.issuedAt)], ['Original scheduled start', item.scope === 'account' ? date(item.appealDeadline) : '—'],
      ['Suspension start', date(item.suspendedFrom)], ['Suspension end', date(item.suspendedUntil)], ['Supporter suspension end', date(item.supporterSuspendedUntil)],
      ['Appeal deadline', date(item.appealDeadline)], ['Submitted', date(item.submittedAt)],
      ['Appeal reason', item.appealReason], ['Status', item.status], ['Review note', item.reviewNote], ['Reviewed', date(item.reviewedAt)],
    ]) {
      const term = document.createElement('dt');
      const description = document.createElement('dd');
      term.textContent = label;
      description.textContent = value ?? '—';
      details.append(term, description);
    }
    report.hidden = !item.reportId;
    reviewForm.hidden = item.status !== 'pending';
    reviewForm.reset();
    updateImpact();
    feedback.textContent = '';
  } catch (error) {
    if (version === detailVersion) feedback.textContent = error.message;
  }
}

close.addEventListener('click', () => { if (!busy) dialog.close(); });
dialog.addEventListener('cancel', event => { if (busy) event.preventDefault(); });
dialog.addEventListener('close', () => { detailVersion++; });
report.addEventListener('click', () => {
  if (current?.reportId) reportDialog = openReportDetail(current.reportId, undefined, { readOnly: true });
});
reviewForm.elements.decision.addEventListener('change', updateImpact);
reviewForm.addEventListener('submit', async event => {
  event.preventDefault();
  if (!current || busy || !window.confirm(get('appealReviewImpact').textContent)) return;
  const id = current.violationRecordId;
  const data = Object.fromEntries(new FormData(reviewForm));
  const submit = reviewForm.querySelector('button[type=submit]');
  busy = submit.disabled = true;
  try {
    await penaltyAppealService.review(id, data);
    dialog.close();
    await load();
  } catch (error) {
    feedback.textContent = error.message;
  } finally {
    busy = submit.disabled = false;
  }
});

filters.addEventListener('submit', event => {
  event.preventDefault();
  applied = Object.fromEntries(new FormData(filters));
  page = 1;
  void load();
});
previous.addEventListener('click', () => { if (page > 1) { page--; void load(); } });
next.addEventListener('click', () => { page++; void load(); });
document.addEventListener('sos:logout', () => {
  sequence++;
  detailVersion++;
  if (reportDialog?.open) reportDialog.close();
  if (dialog.open) dialog.close();
  rows.replaceChildren();
  details.replaceChildren();
  filters.hidden = get('appealTable').hidden = get('appealPages').hidden = true;
}, { once: true });

try {
  await reportService.requireAccess();
  filters.hidden = get('appealTable').hidden = get('appealPages').hidden = false;
  await load();
  const id = new URLSearchParams(location.search).get('appeal');
  if (id) await open(id);
} catch (error) {
  status.textContent = error.message;
}
