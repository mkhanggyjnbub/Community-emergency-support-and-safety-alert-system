import { subscribeAccountUpdates } from '../realtime/accountUpdates.js';
import { accountService } from '../services/accountService.js';
import { loginPage } from '../services/authService.js';
import { evidenceAccessService } from '../services/evidenceAccessService.js';
import { accountPageLink, accountPageParameters } from '../utils/accountNavigation.js';
import { showNotice } from '../components/systemDialog.js';

function renderAccountMessage(body, message, type) {
  const row = document.createElement('tr');
  const cell = document.createElement('td');
  cell.colSpan = type === 'user' ? 7 : 5;
  cell.textContent = message;
  row.append(cell); body.replaceChildren(row);
}

export function renderAccountRows(body, accounts, type, session = null, onPromote = null, onSendAccess = null) {
  body.replaceChildren();
  if (!accounts.length) { renderAccountMessage(body, 'No accounts found.', type); return; }
  for (const account of accounts) {
    const row = document.createElement('tr');
    for (const value of [account.code, account.fullName, account.email, account.role, account.status,
      ...(type === 'user' ? [account.hasEkyc ? 'Confirmed' : 'Unconfirmed'] : [])]) {
      const cell = document.createElement('td'); cell.textContent = value ?? ''; cell.title = value ?? ''; row.append(cell);
    }
    if (type === 'user' && session?.role === 'Administrator' && session?.loginType === 'STAFF'
        && ['Customer', 'Supporter'].includes(account.role)) {
      const roleCell = row.children[3];
      const toggle = document.createElement('button');
      toggle.type = 'button'; toggle.className = 'account-role-switch'; toggle.setAttribute('role', 'switch');
      toggle.setAttribute('aria-checked', String(account.role === 'Supporter'));
      toggle.setAttribute('aria-label', `Supporter role for ${account.fullName || account.code}`);
      toggle.disabled = account.role === 'Supporter' || account.status !== 'active' || !onPromote;
      toggle.title = account.role === 'Supporter' ? 'Already a Supporter' : account.status !== 'active'
        ? 'Only active Customers can be promoted' : 'Promote to Supporter';
      const track = document.createElement('span'); track.className = 'account-role-switch__track'; track.setAttribute('aria-hidden', 'true');
      const label = document.createElement('span'); label.textContent = account.role;
      toggle.append(track, label); roleCell.replaceChildren(toggle);
      toggle.addEventListener('click', async event => {
        event.stopPropagation();
        if (toggle.disabled) return;
        toggle.disabled = true;
        try { await onPromote(account); }
        finally { toggle.disabled = account.role === 'Supporter' || account.status !== 'active'; }
      });
    }
    const statusCell = row.children[4];
    const statusBadge = document.createElement('span');
    statusBadge.className = `status-badge status-${['active', 'suspended', 'deleted', 'pending'].includes(account.status) ? account.status : 'pending'}`;
    statusBadge.textContent = account.status; statusCell.replaceChildren(statusBadge);
    if (type === 'user') {
      const ekycBadge = document.createElement('span');
      ekycBadge.className = `status-badge status-${account.hasEkyc ? 'active' : 'pending'}`;
      ekycBadge.textContent = account.hasEkyc ? 'Confirmed' : 'Unconfirmed'; row.children[5].replaceChildren(ekycBadge);

      const actionCell = document.createElement('td');
      actionCell.className = 'account-evidence-action';
      if (account.id) {
        const accessButton = document.createElement('button');
        accessButton.type = 'button';
        accessButton.className = 'account-evidence-link';
        accessButton.textContent = 'Send Evidence Access';
        accessButton.disabled = !onSendAccess;
        accessButton.setAttribute('aria-label', `Send Evidence Access to ${account.fullName || account.code}`);
        accessButton.addEventListener('click', async event => {
          event.stopPropagation();
          if (accessButton.disabled) return;
          accessButton.disabled = true;
          const sent = await onSendAccess(account);
          if (sent) {
            accessButton.textContent = 'Access sent';
            accessButton.title = 'Waiting for the user to approve';
          } else {
            accessButton.disabled = false;
          }
        });
        actionCell.append(accessButton);
      } else {
        actionCell.textContent = '—';
      }
      row.append(actionCell);
    }
    const href = accountPageLink('user-detail', { id: account.code, type });
    const link = document.createElement('a'); link.className = 'account-row-link';
    link.href = href; link.textContent = account.fullName || account.code;
    link.title = account.fullName || account.code;
    row.children[1].replaceChildren(link);
    row.className = 'account-row';
    row.addEventListener('click', event => {
      if (event.target.closest?.('button, a, input, select, textarea')) return;
      if (globalThis.getSelection?.()?.toString()) return;
      window.location.assign(href);
    });
    body.append(row);
  }
}

export function confirmPromotion(account) {
  return new Promise(resolve => {
    const dialog = document.createElement('dialog'); dialog.className = 'account-promotion-dialog';
    dialog.setAttribute('aria-label', 'Promote to Supporter');
    const heading = document.createElement('h2'); heading.textContent = 'Promote to Supporter';
    const message = document.createElement('p');
    message.textContent = `Are you sure you want to promote ${account.fullName || account.code} from Customer to Supporter?`;
    const hint = document.createElement('p'); hint.className = 'account-promotion-dialog__hint';
    hint.textContent = 'The user will need to sign in again after the role is updated.';
    const actions = document.createElement('div'); actions.className = 'account-promotion-dialog__actions';
    const cancel = document.createElement('button'); cancel.type = 'button'; cancel.className = 'btn-outline'; cancel.textContent = 'Cancel';
    const confirm = document.createElement('button'); confirm.type = 'button'; confirm.className = 'btn-primary'; confirm.textContent = 'Promote to Supporter';
    let confirmed = false;
    cancel.addEventListener('click', () => dialog.close());
    confirm.addEventListener('click', () => { confirmed = true; dialog.close(); });
    dialog.addEventListener('close', () => { dialog.remove(); resolve(confirmed); }, { once: true });
    actions.append(cancel, confirm); dialog.append(heading, message, hint, actions); document.body.append(dialog);
    dialog.showModal(); cancel.focus();
  });
}

export function showSendEvidenceAccessDialog(account, sendAccess) {
  return new Promise(resolve => {
    const dialog = document.createElement('dialog');
    dialog.className = 'account-access-dialog';
    dialog.setAttribute('aria-labelledby', 'account-access-dialog-title');
    const form = document.createElement('form'); form.method = 'dialog';
    const heading = document.createElement('h2'); heading.id = 'account-access-dialog-title'; heading.textContent = 'Send Evidence Access';
    const context = document.createElement('p'); context.className = 'account-access-dialog__context';
    context.textContent = `${account.fullName || account.code} will review this request before access is granted.`;
    const scope = document.createElement('p'); scope.className = 'account-access-dialog__scope';
    scope.textContent = 'The request covers all active Evidence with View and Export permission. Approved access lasts 15 minutes.';
    const label = document.createElement('label'); label.textContent = 'Reason';
    const reason = document.createElement('textarea');
    reason.name = 'reason'; reason.required = true; reason.maxLength = 1000; reason.rows = 4;
    reason.placeholder = 'Explain why access is necessary';
    label.append(reason);
    const error = document.createElement('p'); error.className = 'account-access-dialog__error'; error.setAttribute('role', 'alert'); error.hidden = true;
    const actions = document.createElement('div'); actions.className = 'account-access-dialog__actions';
    const cancel = document.createElement('button'); cancel.type = 'button'; cancel.className = 'btn-outline'; cancel.textContent = 'Cancel';
    const submit = document.createElement('button'); submit.type = 'submit'; submit.className = 'btn-primary'; submit.textContent = 'Send request';
    let completed = false;
    cancel.addEventListener('click', () => dialog.close());
    form.addEventListener('submit', async event => {
      event.preventDefault();
      const value = reason.value.trim();
      if (!value) { reason.focus(); return; }
      error.hidden = true; cancel.disabled = true; submit.disabled = true; submit.textContent = 'Sending...';
      try {
        await sendAccess(value);
        completed = true;
        dialog.close();
      } catch (failure) {
        error.textContent = failure?.message || 'Could not send the access request.';
        error.hidden = false; cancel.disabled = false; submit.disabled = false; submit.textContent = 'Send request';
      }
    });
    dialog.addEventListener('close', () => { dialog.remove(); resolve(completed); }, { once: true });
    actions.append(cancel, submit); form.append(heading, context, scope, label, error, actions); dialog.append(form); document.body.append(dialog);
    dialog.showModal(); reason.focus();
  });
}

export async function mountAccountManagement(root = document) {
  const body = root.getElementById('accountTableBody');
  const search = root.getElementById('searchAccount');
  const role = root.getElementById('roleFilter');
  const status = root.getElementById('statusFilter');
  const ekyc = root.getElementById('ekycFilter');
  const create = root.getElementById('btnCreateAccount');
  const previous = root.getElementById('previousPage');
  const next = root.getElementById('nextPage');
  const info = root.getElementById('pageInfo');
  create.hidden = true;
  let session;
  try { session = await accountService.requireAccess(); }
  catch (error) { renderAccountMessage(body, error.message, 'user'); if (error.status === 401) window.location.assign(loginPage('STAFF')); return; }
  create.hidden = session.role !== 'Administrator';
  let type = accountPageParameters(window.location).get('tab') === 'staff' ? 'staff' : 'user';
  let page = 1, sequence = 0, controller, total = 0, disposed = false, appliedFilters;
  const pageSize = 20;
  function filters() {
    role.replaceChildren();
    for (const [value, label] of [['', 'All Roles'], ...(type === 'user' ? ['Customer', 'Supporter'] : ['Administrator', 'Dispatcher', 'MapModerator']).map(value => [value, value])]) {
      const option = document.createElement('option'); option.value = value; option.textContent = label; role.append(option);
    }
    ekyc.hidden = type !== 'user'; ekyc.value = '';
    root.getElementById('thEkyc').hidden = type !== 'user';
    root.getElementById('thEvidenceAccess').hidden = type !== 'user';
    root.getElementById('userTabs').setAttribute('data-active-tab', type);
    root.getElementById('accountTable')?.setAttribute('data-account-type', type);
    root.querySelectorAll('.user-management-tab').forEach(button => {
      const active = button.dataset.tab === type;
      button.classList.toggle('active', active);
      button.setAttribute('aria-selected', String(active));
      button.tabIndex = active ? 0 : -1;
    });
  }
  function pagination() {
    previous.disabled = page <= 1; next.disabled = page * pageSize >= total;
    info.textContent = `Page ${page} / ${Math.max(1, Math.ceil(total / pageSize))} · ${total} accounts`;
  }
  async function load(background = false) {
    if (disposed) return;
    const current = ++sequence, requestedType = type;
    controller?.abort(); controller = new AbortController();
    if (!background) {
      appliedFilters = { role: role.value, status: status.value, search: search.value.trim(),
        ...(requestedType === 'user' && ekyc.value !== '' ? { ekyc: ekyc.value } : {}) };
      renderAccountMessage(body, 'Loading...', requestedType);
    }
    previous.disabled = true; next.disabled = true;
    try {
      const result = await accountService.fetchAccounts(requestedType, { ...appliedFilters, page, pageSize }, { signal: controller.signal });
      if (current !== sequence) return;
      total = result.totalCount;
      if (page > 1 && !result.items.length) { page = Math.max(1, Math.ceil(total / pageSize)); return load(background); }
      renderAccountRows(body, result.items, requestedType, session, promoteAccount, sendEvidenceAccess); pagination();
      if (!background && !globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches)
        root.getElementById('accountTable')?.animate?.([
          { opacity: 0, transform: `translateX(${requestedType === 'staff' ? '12px' : '-12px'})` },
          { opacity: 1, transform: 'translateX(0)' }
        ], { duration: 240, easing: 'cubic-bezier(.2,.7,.2,1)' });
    } catch (error) {
      if (current !== sequence || error.name === 'AbortError') return;
      if ([401, 403].includes(error.status)) { renderAccountMessage(body, error.message || 'You do not have permission to view accounts.', requestedType); dispose(); return; }
      if (!background) renderAccountMessage(body, error.message || 'Could not load accounts. Press Search to retry.', requestedType);
      else { pagination(); info.textContent += ' · Live update unavailable. Press Search to retry.'; }
    }
  }
  async function promoteAccount(account) {
    if (session.role !== 'Administrator' || session.loginType !== 'STAFF') return;
    if (!await confirmPromotion(account)) return;
    try {
      await accountService.promoteToSupporter(account.code);
      account.role = 'Supporter';
      await load();
    } catch (error) { void showNotice({ title: 'Account not promoted', message: error.message || 'Could not promote this account. Please try again.', tone: 'danger' }); }
  }
  async function sendEvidenceAccess(account) {
    if (session.role !== 'Administrator' || session.loginType !== 'STAFF' || !account.id) return false;
    return showSendEvidenceAccessDialog(account, reason => evidenceAccessService.sendAllActive(account.id, reason));
  }
  root.getElementById('userTabs').addEventListener('click', event => {
    const button = event.target.closest('.user-management-tab');
    if (!button || !['user', 'staff'].includes(button.dataset.tab) || type === button.dataset.tab) return;
    type = button.dataset.tab; page = 1; search.value = ''; status.value = ''; filters(); void load();
  });
  root.getElementById('userTabs').addEventListener('keydown', event => {
    if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
    const tab = root.getElementById(event.key === 'ArrowLeft' || event.key === 'Home' ? 'userTab' : 'staffTab');
    event.preventDefault(); tab.focus(); tab.click();
  });
  root.getElementById('btnFilterSearch').addEventListener('click', () => { page = 1; void load(); });
  search.addEventListener('keydown', event => { if (event.key === 'Enter') { event.preventDefault(); page = 1; void load(); } });
  previous.addEventListener('click', () => { if (page > 1) { page--; void load(); } });
  next.addEventListener('click', () => { if (page * pageSize < total) { page++; void load(); } });
  create.addEventListener('click', () => window.location.assign(accountPageLink('user-create', { type })));
  const stopUpdates = subscribeAccountUpdates(() => load(true), () => type);
  const dispose = () => {
    disposed = true; sequence++; controller?.abort(); stopUpdates();
    document.removeEventListener?.('sos:logout', dispose);
  };
  window.addEventListener('pagehide', dispose, { once: true });
  document.addEventListener?.('sos:logout', dispose, { once: true });
  filters(); await load();
  return dispose;
}
if (document.getElementById('accountTableBody')) void mountAccountManagement();
