import { accountService } from '../services/accountService.js';
import { loginPage } from '../services/authService.js';
import { accountPageLink, accountPageParameters } from '../utils/accountNavigation.js';

function renderAccountMessage(body, message, type) {
  const row = document.createElement('tr');
  const cell = document.createElement('td');
  cell.colSpan = type === 'user' ? 7 : 6;
  cell.textContent = message;
  row.append(cell); body.replaceChildren(row);
}

export function renderAccountRows(body, accounts, type, onAction, session = null, onPromote = null) {
  body.replaceChildren();
  if (!accounts.length) { renderAccountMessage(body, 'No accounts found.', type); return; }
  for (const account of accounts) {
    const row = document.createElement('tr');
    for (const value of [account.code, account.fullName, account.email, account.role, account.status,
      ...(type === 'user' ? [account.hasEkyc ? 'Confirmed' : 'Unconfirmed'] : [])]) {
      const cell = document.createElement('td'); cell.textContent = value ?? ''; row.append(cell);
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
      toggle.addEventListener('click', async () => {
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
    }
    const actions = document.createElement('td'); actions.className = 'table-actions';
    const view = document.createElement('a'); view.className = 'btn-icon'; view.textContent = 'View'; view.title = 'View Details';
    view.href = accountPageLink('user-detail', { id: account.code, type });
    const button = document.createElement('button'); button.className = 'btn-icon';
    const deleted = account.status === 'deleted'; button.textContent = deleted ? 'Restore' : 'Delete'; button.setAttribute('data-action', deleted ? 'restore' : 'delete');
    button.title = deleted ? 'Restore' : 'Delete'; button.setAttribute('aria-label', button.title);
    button.addEventListener('click', async () => {
      if (button.disabled) return;
      button.disabled = true;
      try { await onAction(account.code, type, deleted ? 'active' : 'deleted'); }
      finally { button.disabled = false; }
    });
    actions.append(view);
    if (session?.role === 'Administrator' && !(type === 'staff' && account.id === session.userId)) actions.append(button);
    row.append(actions); body.append(row);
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
  let page = 1, sequence = 0, controller, total = 0;
  const pageSize = 20;
  function filters() {
    role.replaceChildren();
    for (const [value, label] of [['', 'All Roles'], ...(type === 'user' ? ['Customer', 'Supporter'] : ['Administrator', 'Dispatcher', 'MapModerator']).map(value => [value, value])]) {
      const option = document.createElement('option'); option.value = value; option.textContent = label; role.append(option);
    }
    ekyc.hidden = type !== 'user'; ekyc.value = '';
    root.getElementById('thEkyc').hidden = type !== 'user';
    root.querySelectorAll('.user-management-tab').forEach(button => button.classList.toggle('active', button.dataset.tab === type));
  }
  function pagination() {
    previous.disabled = page <= 1; next.disabled = page * pageSize >= total;
    info.textContent = `Page ${page} / ${Math.max(1, Math.ceil(total / pageSize))} · ${total} accounts`;
  }
  async function load() {
    const current = ++sequence, requestedType = type;
    controller?.abort(); controller = new AbortController();
    renderAccountMessage(body, 'Loading...', requestedType); previous.disabled = true; next.disabled = true;
    try {
      const result = await accountService.fetchAccounts(requestedType, { role: role.value, status: status.value, search: search.value.trim(),
        ...(requestedType === 'user' && ekyc.value !== '' ? { ekyc: ekyc.value } : {}), page, pageSize }, { signal: controller.signal });
      if (current !== sequence) return;
      total = result.totalCount;
      if (page > 1 && !result.items.length) { page = Math.max(1, Math.ceil(total / pageSize)); return load(); }
      renderAccountRows(body, result.items, requestedType, changeStatus, session, promoteAccount); pagination();
    } catch (error) {
      if (current !== sequence || error.name === 'AbortError') return;
      renderAccountMessage(body, error.message || 'Could not load accounts. Press Search to retry.', requestedType);
    }
  }
  async function promoteAccount(account) {
    if (session.role !== 'Administrator' || session.loginType !== 'STAFF') return;
    if (!await confirmPromotion(account)) return;
    try {
      await accountService.promoteToSupporter(account.code);
      account.role = 'Supporter';
      await load();
    } catch (error) { alert(error.message || 'Could not promote this account. Please try again.'); }
  }
  async function changeStatus(code, accountType, value) {
    if (!confirm(`Are you sure you want to ${value === 'deleted' ? 'delete' : 'restore'} this account?`)) return;
    try { await accountService.updateAccountStatus(code, accountType, value); await load(); }
    catch (error) { alert(error.message || 'Could not update account.'); }
  }
  root.getElementById('userTabs').addEventListener('click', event => {
    const button = event.target.closest('.user-management-tab');
    if (!button || !['user', 'staff'].includes(button.dataset.tab)) return;
    type = button.dataset.tab; page = 1; search.value = ''; status.value = ''; filters(); void load();
  });
  root.getElementById('btnFilterSearch').addEventListener('click', () => { page = 1; void load(); });
  search.addEventListener('keydown', event => { if (event.key === 'Enter') { event.preventDefault(); page = 1; void load(); } });
  previous.addEventListener('click', () => { if (page > 1) { page--; void load(); } });
  next.addEventListener('click', () => { if (page * pageSize < total) { page++; void load(); } });
  create.addEventListener('click', () => window.location.assign(accountPageLink('user-create', { type })));
  window.addEventListener('pagehide', () => { sequence++; controller?.abort(); }, { once: true });
  filters(); await load();
}
if (document.getElementById('accountTableBody')) void mountAccountManagement();
