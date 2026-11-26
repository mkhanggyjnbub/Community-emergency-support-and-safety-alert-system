import { afterEach, test, vi } from 'vitest';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

const values = new Map();
globalThis.window = { location: { hostname: 'localhost', search: '' }, localStorage: { getItem: key => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: key => values.delete(key) }, addEventListener() {} };
const { accountPageLink, accountPageParameters } = await import('../js/utils/accountNavigation.js');
const { accountService } = await import('../js/services/accountService.js');
const { authService } = await import('../js/services/authService.js');
const { accountApi } = await import('../js/api/accountApi.js');
globalThis.document = { getElementById: () => null, createElement: tag => new Element(tag) };
const { renderAccountRows, mountAccountManagement } = await import('../js/pages/user-management.js');
class Element {
  constructor(tag = 'div') { this.tag = tag; this.children = []; this.events = {}; this.value = ''; this.classList = { toggle() {}, add() {}, remove() {} }; this.style = {}; this.disabled = false; }
  append(...children) { this.children.push(...children); if (this.tag === 'select' && !this.value && children[0]) this.value = children[0].value; }
  appendChild(child) { this.append(child); return child; }
  replaceChildren(...children) { this.children = children; if (this.tag === 'select') this.value = ''; }
  focus() {}
  setAttribute(key, value) { this[key] = value; }
  addEventListener(event, handler) { this.events[event] = handler; }
  set innerHTML(_) { throw new Error('Untrusted HTML assignment'); }
  set textContent(value) { this.text = String(value); this.children = []; }
  get textContent() { return this.text ?? ''; }
}

afterEach(() => vi.restoreAllMocks());

test('UT079-01 fetchAccounts sends filters as data and returns the paged contract', async () => {
  let url;
  globalThis.fetch = async value => { url = value; return new Response(JSON.stringify({ success: true, data: { items: [], totalCount: 0, page: 2, pageSize: 20 } }), { status: 200 }); };
  const result = await accountService.fetchAccounts('user', { search: "O'Connor & other", ekyc: false, page: 2 });
  const parsed = new URL(url);
  assert.equal(parsed.searchParams.get('search'), "O'Connor & other");
  assert.equal(parsed.searchParams.get('ekyc'), 'false');
  assert.equal(parsed.searchParams.get('page'), '2');
  assert.equal(parsed.searchParams.has('$filter'), false);
  assert.deepEqual(result.items, []);
});
for (const [id, role] of [
  ['UT078-01', 'Administrator'],
  ['UT078-02', 'Dispatcher'],
  ['UT078-03', 'MapModerator'],
]) {
  test(`${id} requireAccess enforces Administrator-only access for ${role}`, async () => {
    vi.spyOn(authService, 'getSession').mockResolvedValue({ role, loginType: 'STAFF' });
    if (role === 'Administrator') {
      assert.deepEqual(await accountService.requireAccess(), { role, loginType: 'STAFF' });
    } else {
      await assert.rejects(accountService.requireAccess(), error => error.status === 403);
    }
  });
}

test('UT078-04 requireAccess allows an Administrator to create accounts', async () => {
  vi.spyOn(authService, 'getSession').mockResolvedValue({ role: 'Administrator', loginType: 'STAFF' });
  assert.equal((await accountService.requireAccess({ create: true })).role, 'Administrator');
});

for (const [id, role] of [
  ['UT078-05', 'Dispatcher'],
  ['UT078-06', 'MapModerator'],
]) {
  test(`${id} requireAccess rejects account creation by ${role}`, async () => {
    vi.spyOn(authService, 'getSession').mockResolvedValue({ role, loginType: 'STAFF' });
    await assert.rejects(
      accountService.requireAccess({ create: true }),
      error => error.status === 403 && error.message === 'You do not have permission to manage these accounts.',
    );
  });
}

test('UT078-07 requireAccess rejects a USER login even with an Administrator role', async () => {
  vi.spyOn(authService, 'getSession').mockResolvedValue({ role: 'Administrator', loginType: 'USER' });
  await assert.rejects(
    accountService.requireAccess(),
    error => error.status === 403 && error.message === 'You do not have permission to manage these accounts.',
  );
});

test('UT078-08 requireAccess rejects an absent session as unauthenticated', async () => {
  vi.spyOn(authService, 'getSession').mockResolvedValue(null);
  await assert.rejects(
    accountService.requireAccess(),
    error => error.status === 401 && error.message === 'You do not have permission to manage these accounts.',
  );
});

test('UT078-09 requireAccess rejects an unsupported STAFF role', async () => {
  vi.spyOn(authService, 'getSession').mockResolvedValue({ role: 'Customer', loginType: 'STAFF' });
  await assert.rejects(
    accountService.requireAccess(),
    error => error.status === 403 && error.message === 'You do not have permission to manage these accounts.',
  );
});

test('UT079-02 fetchAccounts rejects a missing response envelope', async () => {
  vi.spyOn(accountApi, 'getAccounts').mockResolvedValue(null);
  await assert.rejects(accountService.fetchAccounts('user'), error => error.message === 'Invalid account list response.');
});

test('UT079-03 fetchAccounts rejects an unsuccessful response envelope', async () => {
  vi.spyOn(accountApi, 'getAccounts').mockResolvedValue({ success: false, data: { items: [], totalCount: 0 } });
  await assert.rejects(accountService.fetchAccounts('user'), error => error.message === 'Invalid account list response.');
});

test('UT079-04 fetchAccounts rejects a non-array items value', async () => {
  vi.spyOn(accountApi, 'getAccounts').mockResolvedValue({ success: true, data: { items: null, totalCount: 0 } });
  await assert.rejects(accountService.fetchAccounts('user'), error => error.message === 'Invalid account list response.');
});

test('UT079-05 fetchAccounts rejects a non-integer total count', async () => {
  vi.spyOn(accountApi, 'getAccounts').mockResolvedValue({ success: true, data: { items: [], totalCount: 1.5 } });
  await assert.rejects(accountService.fetchAccounts('user'), error => error.message === 'Invalid account list response.');
});

test('UT079-06 fetchAccounts forwards filters and cancellation options unchanged', async () => {
  const controller = new AbortController();
  const getAccounts = vi.spyOn(accountApi, 'getAccounts').mockResolvedValue({
    success: true,
    data: { items: [], totalCount: 0 },
  });

  await accountService.fetchAccounts('staff', { page: 2 }, { signal: controller.signal });
  assert.deepEqual(getAccounts.mock.calls[0], [
    'staff',
    { page: 2 },
    { signal: controller.signal },
  ]);
});

test('UT079-07 fetchAccounts propagates an API rejection unchanged', async () => {
  const failure = Object.assign(new Error('Network unavailable'), { status: 503 });
  vi.spyOn(accountApi, 'getAccounts').mockRejectedValue(failure);
  await assert.rejects(accountService.fetchAccounts('user'), error => error === failure);
});
test('account table renders untrusted fields as text and encodes detail links', () => {
  const body = new Element();
  const payload = '<img src=x onerror=alert(1)>';
  renderAccountRows(body, [{ code: "A'&B", fullName: payload, email: payload, role: 'Customer', status: 'active' }], 'user');
  assert.equal(body.children[0].children[1].children[0].textContent, payload);
  assert.equal(body.children[0].children[2].textContent, payload);
  const link = body.children[0].children[1].children[0];
  assert.equal(accountPageParameters(new URL(link.href, 'http://localhost')).get('id'), "A'&B");
});
test('an older user response cannot overwrite the newer staff tab', async () => {
  const originalAccess = accountService.requireAccess, originalFetch = accountService.fetchAccounts;
  const ids = ['accountTableBody', 'searchAccount', 'roleFilter', 'statusFilter', 'ekycFilter', 'btnCreateAccount', 'previousPage', 'nextPage', 'pageInfo', 'thEkyc', 'thEvidenceAccess', 'userTabs', 'btnFilterSearch'];
  const nodes = Object.fromEntries(ids.map(id => [id, new Element()]));
  const root = { getElementById: id => nodes[id], querySelectorAll: () => [] };
  const requests = [];
  try {
    accountService.requireAccess = async () => ({ role: 'Dispatcher', loginType: 'STAFF' });
    accountService.fetchAccounts = (type, filters, options) => new Promise(resolve => requests.push({ type, resolve, options }));
    const mounted = mountAccountManagement(root);
    await new Promise(setImmediate);
    nodes.userTabs.events.click({ target: { closest: () => ({ dataset: { tab: 'staff' } }) } });
    assert.equal(requests[0].options.signal.aborted, true);
    requests[1].resolve({ items: [{ code: 'STAFF', fullName: 'New staff', status: 'active', role: 'Dispatcher' }], totalCount: 1 });
    await new Promise(setImmediate);
    requests[0].resolve({ items: [{ code: 'USER', fullName: 'Old user', status: 'active', role: 'Customer' }], totalCount: 1 });
    await mounted;
    assert.equal(nodes.accountTableBody.children[0].children[0].textContent, 'STAFF');
    assert.equal(nodes.btnCreateAccount.hidden, true);
  } finally { accountService.requireAccess = originalAccess; accountService.fetchAccounts = originalFetch; }
});

test('create preview stays text-only and Staff tab keeps the relaxed password contract', async () => {
  const originalDocument = globalThis.document, originalAccess = accountService.requireAccess, originalCreate = accountService.createAccount;
  const ids = ['accountType', 'role', 'createAccountForm', 'btnSubmit', 'createError', 'fullName', 'email', 'phoneNumber', 'password', 'passwordHint', 'previewName', 'previewInitials', 'previewEmail', 'previewPhone', 'previewRole', 'previewType', 'toggleAccountPassword'];
  const nodes = Object.fromEntries(ids.map(id => [id, new Element()]));
  nodes.role.tag = 'select'; nodes.accountType.value = 'user'; nodes.password.type = 'password';
  const tabs = ['user', 'staff'].map(type => Object.assign(new Element(), { dataset: { tab: type } }));
  let sent;
  try {
    globalThis.document = { getElementById: id => nodes[id], querySelectorAll: () => tabs, createElement: tag => new Element(tag) };
    accountService.requireAccess = async () => ({ role: 'Administrator', loginType: 'STAFF' });
    accountService.createAccount = async data => { sent = data; return { code: 'test' }; };
    globalThis.alert = () => {};
    await import('../js/pages/user-create.js?preview-test');
    nodes.fullName.value = '<b>Demo Admin</b>';
    nodes.email.value = 'demo@example.test'; nodes.phoneNumber.value = '0912345678';
    nodes.createAccountForm.events.input();
    assert.equal(nodes.previewName.textContent, '<b>Demo Admin</b>');
    assert.equal(nodes.previewEmail.textContent, 'demo@example.test');
    tabs[1].events.click({ currentTarget: tabs[1] });
    assert.equal(nodes.previewType.textContent, 'Staff');
    assert.equal(nodes.password.minLength, 6);
    assert.match(nodes.passwordHint.textContent, /6 characters/);
    nodes.toggleAccountPassword.events.click({ currentTarget: nodes.toggleAccountPassword });
    assert.equal(nodes.password.type, 'text');
    assert.equal(nodes.toggleAccountPassword['aria-pressed'], 'true');
    nodes.password.value = '123456';
    await nodes.createAccountForm.events.submit({ preventDefault() {} });
    assert.equal(sent.accountType, 'staff');
    assert.equal(sent.password, '123456');
    assert.equal(window.location.href, 'user-management.html#tab=staff');
  } finally { globalThis.document = originalDocument; accountService.requireAccess = originalAccess; accountService.createAccount = originalCreate; }
});

test('account identity and type survive the static server clean-URL redirect', () => {
  const original = new URL(accountPageLink('user-detail', { id: "STF-A'&B", type: 'staff' }), 'http://localhost:3000/pages/user/');
  // A 301 Location without a fragment inherits the fragment from the requested URL.
  const redirected = new URL('/pages/user/user-detail', original);
  redirected.hash = original.hash;
  assert.equal(redirected.search, '');
  assert.equal(accountPageParameters(redirected).get('id'), "STF-A'&B");
  assert.equal(accountPageParameters(redirected).get('type'), 'staff');
  assert.equal(accountPageParameters(new URL('http://localhost/user-detail?id=legacy&type=user')).get('id'), 'legacy');
  assert.equal(accountPageParameters(new URL('http://localhost/user-create#type=staff')).get('type'), 'staff');
});
test('edit, delete and restore retain the selected code and account type in API requests', async () => {
  const calls = [];
  globalThis.fetch = async (url, options) => { calls.push({ url: new URL(url), body: JSON.parse(options.body) }); return new Response(JSON.stringify({ success: true, data: true }), { status: 200 }); };
  await accountService.updateAccountBasicInfo("STF-A'&B", 'staff', { fullName: 'Test', email: 'test@example.test' });
  await accountService.updateAccountStatus("STF-A'&B", 'staff', 'deleted');
  await accountService.updateAccountStatus("STF-A'&B", 'staff', 'active');
  assert.match(calls[0].url.pathname, /basic-info$/);
  for (const call of calls) {
    assert.equal(decodeURIComponent(call.url.pathname.split('/')[3]), "STF-A'&B");
    assert.equal(call.url.searchParams.get('type'), 'staff');
  }
  assert.equal(calls[1].body.status, 'deleted');
  assert.equal(calls[2].body.status, 'active');
});
test('opening detail without an account shows an inline message and does not call detail API', async () => {
  const originalDocument = globalThis.document, originalAccess = accountService.requireAccess, originalDetail = accountService.getAccountDetail;
  const loading = new Element();
  let requested = false;
  try {
    globalThis.document = { getElementById: () => null, querySelectorAll: () => [], createElement: tag => new Element(tag) };
    const { init } = await import('../js/pages/user-detail.js?missing-account');
    globalThis.document.getElementById = id => id === 'loadingIndicator' ? loading : null;
    window.location.search = ''; window.location.hash = '';
    accountService.requireAccess = async () => ({ role: 'Administrator', loginType: 'STAFF' });
    accountService.getAccountDetail = async () => { requested = true; };
    await init();
    assert.equal(requested, false);
    assert.equal(loading.role, 'alert');
    assert.match(loading.children[0].textContent, /No account selected/);
    assert.equal(loading.children[1].href, 'user-management.html');
  } finally { globalThis.document = originalDocument; accountService.requireAccess = originalAccess; accountService.getAccountDetail = originalDetail; }
});

test('user detail credibility panels follow staff permissions', async () => {
  const originalDocument = globalThis.document;
  try {
    globalThis.document = { getElementById: () => null, querySelectorAll: () => [] };
    const { credibilityAccessForRole } = await import('../js/pages/user-detail.js?credibility-access');
    assert.deepEqual(credibilityAccessForRole('Administrator'), {
      canViewHistory: true,
      canManageRestoreRequests: true
    });
    assert.deepEqual(credibilityAccessForRole('Dispatcher'), {
      canViewHistory: true,
      canManageRestoreRequests: false
    });
    assert.deepEqual(credibilityAccessForRole(' dispatcher '), {
      canViewHistory: true,
      canManageRestoreRequests: false
    });
    assert.deepEqual(credibilityAccessForRole('MapModerator'), {
      canViewHistory: false,
      canManageRestoreRequests: false
    });
  } finally { globalThis.document = originalDocument; }
});

test('credibility detail sections stay in the main column', async () => {
  const css = await readFile(new URL('../css/pages/user-detail.css', import.meta.url), 'utf8');
  assert.match(css, /\.account-page \.credibility-section\s*\{[^}]*grid-column:2/);
  assert.match(css, /@media\(max-width:800px\)[^{]*\{[^}]*\.account-page \.detail-container[^}]*\}[^}]*\.account-page \.profile-header-card[^}]*\}[^}]*\.account-page \.credibility-section\s*\{[^}]*grid-column:1/);
});

test('supporter account detail groups both point histories in one section', async () => {
  const html = await readFile(new URL('../pages/user/user-detail.html', import.meta.url), 'utf8');
  assert.match(html, /data-account-point-history="credibility"/);
  assert.match(html, /data-account-point-history="support"/);
  assert.match(html, /id="accountCredibilityHistoryPanel"/);
  assert.match(html, /id="accountSupportHistoryPanel"/);
  assert.match(html, /Cumulative points · Maximum 100/);
  assert.match(html, />Point History</);
});

test('account detail links to the standalone point restore workspace', async () => {
  const detail = await readFile(new URL('../pages/user/user-detail.html', import.meta.url), 'utf8');
  const restore = await readFile(new URL('../pages/credibility/restore-requests.html', import.meta.url), 'utf8');
  assert.match(detail, /id="accountRestoreRequestsLink"/);
  assert.doesNotMatch(detail, /id="reviewRestoreModal"/);
  assert.match(restore, /id="restoreAccountsBody"/);
  assert.match(restore, /id="restoreRequestsBody"/);
  assert.match(restore, /<option value="credibility">/);
  assert.match(restore, /<option value="support">/);
  assert.match(restore, /id="viewOriginalReport"/);
});

test('list has no action column and exposes a native detail link for every staff role', () => {
  const body = new Element();
  const account = { id: 'self', code: 'ADMIN', fullName: 'Admin', role: 'Administrator', status: 'active' };
  for (const role of ['Dispatcher', 'Administrator']) {
    renderAccountRows(body, [account], 'staff', { role, userId: 'other' });
    assert.equal(body.children[0].children.length, 5);
    assert.equal(body.children[0].children[1].children[0].tag, 'a');
  }
});
