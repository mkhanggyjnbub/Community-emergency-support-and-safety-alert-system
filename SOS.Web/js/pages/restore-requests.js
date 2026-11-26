import { penaltyAppealService } from "../services/penaltyAppealService.js";
import { credibilityService } from '../services/credibilityService.js';
import { supporterPerformanceService } from '../services/supporterPerformanceService.js';
import { reportService } from '../services/reportService.js';
import { openReportDetail } from './report-management.js';

const get = id => document.getElementById(id);
const date = value => value ? new Date(value).toLocaleString() : '—';
const pageSize = 20;

function row(body, values, actionLabel, action) {
  const entry = body.insertRow();
  for (const value of values) entry.insertCell().textContent = value ?? '—';
  const button = document.createElement('button');
  button.type = 'button';
  button.className = 'btn-outline';
  button.textContent = actionLabel;
  button.addEventListener('click', action);
  entry.insertCell().append(button);
}

export async function mountRestoreRequests() {
  const message = get('restorePageMessage');
  try {
    await reportService.requireAccess();
  } catch (error) {
    message.textContent = error.message;
    return;
  }

  const accounts = get('restoreAccounts');
  const requests = get('restoreRequests');
  const accountBody = get('restoreAccountsBody');
  const requestBody = get('restoreRequestsBody');
  const dialog = get('reviewRestoreModal');
  const form = get('reviewRestoreForm');
  const submit = get('submitReviewRestore');
  const cancel = get('cancelReviewRestore');
  const close = get('closeReviewRestoreModal');
  const decision = get('reviewDecision');
  const points = get('reviewRestoredPoints');
  const note = get('reviewNote');
  const reportLink = get('viewOriginalReport');
  const feedback = get('reviewRestoreFeedback');
  const previous = get('restorePagePrevious');
  const next = get('restorePageNext');
  const typeControl = get('restorePointType');
  const searchInput = get('restoreSearch');
  const searchLabel = get('restoreSearchLabel');
  const parameters = new URLSearchParams(window.location.search);
  let account = null;
  let accountPage = 1;
  let requestPage = 1;
  let status = 'pending';
  let search = '';
  let sequence = 0;
  let selected = null;
  let originalReportDialog = null;
  let busy = false;
  let disposed = false;

  const pointType = () => typeControl.value;
  const support = type => type === 'support';
  const deduction = (item, type) => support(type) ? item.deductedPoints : Math.min(Math.abs(item.pointDelta), 2147483647);
  const reason = (item, type) => support(type) ? item.deductionReason : item.historyReason;
  const deductionLabel = (item, type) => {
    const points = deduction(item, type);
    if (!item.penaltyAppealId) return `-${points} points`;
    const effects = [];
    if (points) effects.push(`-${points} credibility`);
    if (item.deductedSupportPoints) effects.push(`-${item.deductedSupportPoints} Support Points`);
    if (item.hasAccountSuspension) effects.push('Account suspension');
    return effects.join(' · ') || 'Penalty appeal';
  };
  const requestDetail = (id, type) => support(type)
    ? supporterPerformanceService.getRestoreRequestById(id)
    : credibilityService.getRestoreRequestById(id);

  function showAccount(item, type = item.credibilityCount === 0 ? 'support' : 'credibility') {
    account = item;
    requestPage = 1;
    typeControl.value = type;
    accounts.hidden = true;
    searchInput.hidden = searchLabel.hidden = true;
    requests.hidden = false;
    get('restoreAccountHeading').textContent = item.fullName;
    void load();
  }

  async function load() {
    if (disposed) return;
    const current = ++sequence;
    const owner = account;
    const body = owner ? requestBody : accountBody;
    const type = pointType();
    const pageNumber = owner ? requestPage : accountPage;
    body.replaceChildren();
    message.textContent = 'Loading…';
    previous.disabled = next.disabled = true;

    const options = { status, pageNumber, pageSize };
    try {
      const result = !owner
        ? await credibilityService.fetchRestoreAccounts({ ...options, search })
        : support(type)
          ? await supporterPerformanceService.getRestoreRequests({ ...options, requesterUserId: owner.userId })
          : await credibilityService.fetchRestoreRequests({ ...options, targetUserId: owner.userId });
      if (current !== sequence) return;

      const totalPages = Math.max(1, result.totalPages);
      if (pageNumber > totalPages) {
        if (owner) requestPage = totalPages;
        else accountPage = totalPages;
        await load();
        return;
      }

      message.textContent = result.items.length ? '' : 'No restore requests found.';
      get('restorePageInfo').textContent = `Page ${pageNumber} of ${totalPages}`;
      previous.disabled = pageNumber <= 1;
      next.disabled = pageNumber >= totalPages;

      for (const item of result.items) {
        if (owner) {
          row(body, [deductionLabel(item, type), reason(item, type), item.requestContent,
            item.status, date(item.createdAt)], item.status === 'pending' ? 'Review' : 'View',
          () => openRequest(item.restoreRequestId, type));
        } else {
          row(body, [item.fullName, item.email, item.role, item.requestCount], 'View requests', () => showAccount(item));
        }
      }
    } catch (error) {
      if (current === sequence) message.textContent = error.message || 'Could not load restore requests. Apply the filters to retry.';
    }
  }

  function updateDecision() {
    const appeal = selected?.item.penaltyAppealId;
    const approved = decision.value === 'approved';
    get('reviewAppealImpact').hidden = !appeal || selected.item.status !== 'pending';
    get('reviewAppealImpact').textContent = approved
      ? 'Approval restores eligible deductions and reverses this penalty.'
      : selected?.item.hasAccountSuspension ? 'Rejection starts a scheduled suspension immediately or keeps the existing dates if it already started.' : 'Rejection keeps the original penalty in effect.';
    get('restoredPointsGroup').hidden = !approved || !!appeal;
    points.required = approved && !appeal && selected?.item.status === 'pending';
  }

  function showReview(item, type) {
    selected = { item, type };
    const pending = item.status === 'pending';
    const maximum = deduction(item, type);
    const requestLabel = item.penaltyAppealId ? 'penalty appeal' : `${support(type) ? 'Support Point' : 'credibility'} restore request`;
    get('reviewRestoreTitle').textContent = `${pending ? 'Review' : 'View'} ${requestLabel}`;
    get('reviewDeduction').textContent = deductionLabel(item, type);
    get('reviewOriginalReason').textContent = reason(item, type);
    get('reviewRequestReason').textContent = item.requestContent;
    decision.value = pending ? 'approved' : item.status;
    decision.disabled = !pending;
    points.max = String(maximum);
    points.value = pending ? String(maximum) : (item.restoredPoints ?? '');
    points.disabled = !pending || !!item.penaltyAppealId;
    get('reviewPointsHint').textContent = `Originally deducted: ${maximum} points.`;
    note.value = pending ? '' : (item.reviewNote || 'No review note.');
    note.disabled = !pending;
    reportLink.hidden = !item.sourceReportId;
    submit.hidden = !pending;
    cancel.textContent = pending ? 'Cancel' : 'Close';
    feedback.textContent = '';
    updateDecision();
    dialog.showModal();
    (pending ? note : cancel).focus();
  }

  let detailSequence = 0;
  async function openRequest(id, type, fromLink = false) {
    const current = ++detailSequence;
    const currentList = sequence;
    message.textContent = 'Loading restore request…';
    try {
      const item = await requestDetail(id, type);
      if (current !== detailSequence || currentList !== sequence || dialog.open) return;
      message.textContent = '';
      if (fromLink) {
        status = '';
        get('restoreStatus').value = '';
        showAccount({ userId: item.requesterUserId, fullName: item.requesterName }, type);
      }
      showReview(item, type);
    } catch (error) {
      if (current === detailSequence && currentList === sequence)
        message.textContent = error.message || 'Could not open the restore request.';
    }
  }

  function dismiss() {
    if (!busy) dialog.close();
  }

  close.addEventListener('click', dismiss);
  cancel.addEventListener('click', dismiss);
  decision.addEventListener('change', updateDecision);
  dialog.addEventListener('cancel', event => {
    event.preventDefault();
    dismiss();
  });
  dialog.addEventListener('close', () => { selected = null; });
  reportLink.addEventListener('click', () => {
    const id = selected?.item.sourceReportId;
    if (id) originalReportDialog = openReportDetail(id, undefined, { readOnly: true });
  });
  form.addEventListener('submit', async event => {
    event.preventDefault();
    if (busy || selected?.item.status !== 'pending') return;
    busy = submit.disabled = true;
    feedback.textContent = '';
    const { item, type } = selected;
    const payload = {
      decision: decision.value,
      restoredPoints: decision.value === 'approved' && !item.penaltyAppealId ? Number(points.value) : null,
      reviewNote: note.value.trim(),
    };
    try {
      const service = support(type) ? supporterPerformanceService : credibilityService;
      await service.reviewRestoreRequest(item.restoreRequestId, payload);
      dialog.close();
      await load();
    } catch (error) {
      feedback.textContent = error.message || 'Could not review the restore request.';
    } finally {
      busy = submit.disabled = false;
    }
  });

  get('restoreFilters').addEventListener('submit', event => {
    event.preventDefault();
    status = get('restoreStatus').value;
    if (!account) search = searchInput.value.trim();
    accountPage = requestPage = 1;
    void load();
  });
  typeControl.addEventListener('change', () => {
    requestPage = 1;
    void load();
  });
  get('restoreBack').addEventListener('click', () => {
    account = null;
    requests.hidden = true;
    accounts.hidden = false;
    searchInput.hidden = searchLabel.hidden = false;
    void load();
  });
  const move = offset => {
    if (account) requestPage += offset;
    else accountPage += offset;
    void load();
  };
  previous.addEventListener('click', () => move(-1));
  next.addEventListener('click', () => move(1));

  const refresh = () => { if (!dialog.open) void load(); };
  document.addEventListener('sos:restore-request-changed', refresh);
  document.addEventListener('sos:logout', () => {
    disposed = true;
    document.removeEventListener('sos:restore-request-changed', refresh);
    sequence++;
    detailSequence++;
    if (originalReportDialog?.open) originalReportDialog.close();
    if (dialog.open) dialog.close();
    accounts.hidden = requests.hidden = true;
    get('restoreFilters').hidden = get('restorePagination').hidden = true;
    accountBody.replaceChildren();
    requestBody.replaceChildren();
    message.textContent = '';
  }, { once: true });

  get('restoreFilters').hidden = accounts.hidden = get('restorePagination').hidden = false;
  const linkedId = parameters.get('request');
  const linkedUser = parameters.get('user');
  const linkedAppeal = parameters.get('appeal');
  if (linkedAppeal) {
    try {
      const appeal = await penaltyAppealService.detail(linkedAppeal);
      if (disposed) return;
      if (!appeal.restoreRequestId) throw new Error('Restore request not found.');
      await openRequest(appeal.restoreRequestId, 'credibility', true);
    } catch (error) {
      if (disposed) return;
      await load();
      if (!disposed) message.textContent = error.message;
    }
  } else if (linkedId) {
    void openRequest(linkedId, parameters.get('type') === 'support' ? 'support' : 'credibility', true);
  } else if (linkedUser) {
    try {
      const [credibility, supportPoints] = await Promise.all([
        credibilityService.fetchRestoreRequests({ targetUserId: linkedUser, pageSize: 1 }),
        supporterPerformanceService.getRestoreRequests({ requesterUserId: linkedUser, pageSize: 1 }),
      ]);
      const item = credibility.items[0] || supportPoints.items[0];
      if (disposed) return;
      if (item) {
        status = '';
        get('restoreStatus').value = '';
        showAccount({ userId: linkedUser, fullName: item.requesterName, credibilityCount: credibility.totalItems });
      }
      else void load();
    } catch {
      void load();
    }
  } else {
    void load();
  }
}

if (document.getElementById('restoreAccounts')) void mountRestoreRequests();
