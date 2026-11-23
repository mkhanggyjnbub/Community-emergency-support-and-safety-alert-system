// @vitest-environment jsdom
import { test, expect, vi, afterEach } from 'vitest';
vi.mock('../js/services/accountService.js', () => ({ accountService: { updateAccountStatus: vi.fn() } }));
vi.mock('../js/services/authService.js', () => ({ loginPage: () => '/login' }));
import { accountService } from '../js/services/accountService.js';
import { renderAccountRows, showEvidenceAccessRequestDialog } from '../js/pages/user-management.js';
import { mountAccountStatusActions } from '../js/components/accountStatusActions.js';

afterEach(() => { vi.unstubAllGlobals(); vi.restoreAllMocks(); vi.clearAllMocks(); document.body.replaceChildren(); });

test('rows open details while row actions remain independent', async () => {
  const navigate = vi.fn(), promote = vi.fn().mockResolvedValue(), requestAccess = vi.fn().mockResolvedValue(true);
  vi.stubGlobal('window', { location: { assign: navigate } });
  const body = document.createElement('tbody'); document.body.append(body);
  renderAccountRows(body, [{ id: '018f4f78-88f6-7a36-bf21-72e3823db917', code: 'CODE', fullName: 'Long name', email: 'long@example.test', role: 'Customer', status: 'active' }],
    'user', { role: 'Administrator', loginType: 'STAFF' }, promote, requestAccess);
  expect(body.querySelectorAll('td')).toHaveLength(7);
  expect(body.querySelector('a').textContent).toBe('Long name');
  const evidenceButton = body.querySelector('.account-evidence-link');
  expect(evidenceButton.textContent).toBe('Request access');
  evidenceButton.click();
  await Promise.resolve();
  expect(requestAccess).toHaveBeenCalledTimes(1);
  expect(evidenceButton.textContent).toBe('Request sent');
  expect(navigate).not.toHaveBeenCalled();
  body.querySelector('[role="switch"]').click();
  await Promise.resolve();
  expect(promote).toHaveBeenCalledTimes(1);
  expect(navigate).not.toHaveBeenCalled();
  body.querySelector('td').click();
  expect(navigate).toHaveBeenCalledWith(expect.stringContaining('user-detail'));
});

test('Evidence access dialog submits the administrator reason', async () => {
  const originalShowModal = HTMLDialogElement.prototype.showModal;
  const originalClose = HTMLDialogElement.prototype.close;
  HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  HTMLDialogElement.prototype.close = function () {
    this.open = false;
    this.dispatchEvent(new Event('close'));
  };
  try {
    const createRequest = vi.fn().mockResolvedValue({ requestId: 'request-1' });
    const result = showEvidenceAccessRequestDialog(
      { code: 'USER01', fullName: 'Nguyen Van A' },
      createRequest,
    );
    const dialog = document.querySelector('.account-access-dialog');
    expect(dialog.textContent).toContain('Nguyen Van A');
    expect(dialog.textContent).toContain('Reason');
    dialog.querySelector('textarea').value = 'Verify incident evidence';
    dialog.querySelector('form').dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await vi.waitFor(() => expect(createRequest).toHaveBeenCalledWith('Verify incident evidence'));
    await expect(result).resolves.toBe(true);
  } finally {
    if (originalShowModal) HTMLDialogElement.prototype.showModal = originalShowModal;
    else delete HTMLDialogElement.prototype.showModal;
    if (originalClose) HTMLDialogElement.prototype.close = originalClose;
    else delete HTMLDialogElement.prototype.close;
  }
});

function actions(profile, session) {
  document.body.innerHTML = '<button id="btnToggleStatus">Suspend</button><button id="btnDeleteAccount"><span>Delete Account</span></button>';
  const reload = vi.fn();
  mountAccountStatusActions(profile, 'user', session, document, reload);
  return { suspend: document.getElementById('btnToggleStatus'), remove: document.getElementById('btnDeleteAccount'), reload };
}
const admin = { role: 'Administrator', loginType: 'STAFF', userId: 'admin' };
const profile = { id: 'user', code: 'CODE', status: 'active' };

test('deletion needs confirmation and prevents duplicate mutations', async () => {
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
  const { suspend, remove, reload } = actions(profile, admin);
  await remove.onclick(); expect(accountService.updateAccountStatus).not.toHaveBeenCalled();
  confirm.mockReturnValue(true);
  let resolve;
  accountService.updateAccountStatus.mockImplementation(() => new Promise(r => { resolve = r; }));
  const operation = remove.onclick();
  await remove.onclick(); await suspend.onclick();
  expect(accountService.updateAccountStatus).toHaveBeenCalledTimes(1);
  expect(accountService.updateAccountStatus).toHaveBeenCalledWith('CODE', 'user', 'deleted');
  resolve(true); await operation; expect(reload).toHaveBeenCalledTimes(1);
});

test('read-only staff and self cannot mutate; deleted accounts can be restored', async () => {
  vi.spyOn(window, 'confirm').mockReturnValue(true);
  for (const session of [{ role: 'Dispatcher', loginType: 'STAFF' }, { ...admin, userId: 'user' }]) {
    const { suspend, remove } = actions(profile, session);
    expect(suspend.hidden).toBe(true); expect(remove.hidden).toBe(true);
    await remove.onclick(); expect(accountService.updateAccountStatus).not.toHaveBeenCalled();
  }
  accountService.updateAccountStatus.mockResolvedValue(true);
  const { suspend, remove } = actions({ ...profile, status: 'deleted' }, admin);
  expect(suspend.hidden).toBe(true); expect(remove.textContent).toContain('Restore');
  await remove.onclick(); expect(accountService.updateAccountStatus).toHaveBeenCalledWith('CODE', 'user', 'active');
});
