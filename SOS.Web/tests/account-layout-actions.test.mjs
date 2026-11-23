// @vitest-environment jsdom
import { test, expect, vi, afterEach } from 'vitest';
vi.mock('../js/services/accountService.js', () => ({ accountService: { updateAccountStatus: vi.fn() } }));
vi.mock('../js/services/authService.js', () => ({ loginPage: () => '/login' }));
import { accountService } from '../js/services/accountService.js';
import { renderAccountRows } from '../js/pages/user-management.js';
import { mountAccountStatusActions } from '../js/components/accountStatusActions.js';

afterEach(() => { vi.unstubAllGlobals(); vi.restoreAllMocks(); vi.clearAllMocks(); document.body.replaceChildren(); });

test('rows open details while the promotion switch remains independent', async () => {
  const navigate = vi.fn(), promote = vi.fn().mockResolvedValue();
  vi.stubGlobal('window', { location: { assign: navigate } });
  const body = document.createElement('tbody'); document.body.append(body);
  renderAccountRows(body, [{ code: 'CODE', fullName: 'Long name', email: 'long@example.test', role: 'Customer', status: 'active' }],
    'user', { role: 'Administrator', loginType: 'STAFF' }, promote);
  expect(body.querySelectorAll('td')).toHaveLength(6);
  expect(body.querySelector('a').textContent).toBe('Long name');
  body.querySelector('[role="switch"]').click();
  await Promise.resolve();
  expect(promote).toHaveBeenCalledTimes(1);
  expect(navigate).not.toHaveBeenCalled();
  body.querySelector('td').click();
  expect(navigate).toHaveBeenCalledWith(expect.stringContaining('user-detail'));
});

function actions(profile, session) {
  document.body.innerHTML = '<button id="btnToggleStatus">Suspend</button><button id="btnDeleteAccount"><span>Delete Account</span></button>';
  const reload = vi.fn();
  mountAccountStatusActions(profile, 'user', session, document, reload);
  return { suspend: document.getElementById('btnToggleStatus'), remove: document.getElementById('btnDeleteAccount'), reload };
}
const admin = { role: 'Administrator', loginType: 'STAFF', userId: 'admin' };
const profile = { id: 'user', code: 'CODE', status: 'active' };

test('pending registration cannot be banned or deleted', async () => {
  const { suspend, remove } = actions({ ...profile, status: 'pending' }, admin);
  expect(suspend.hidden).toBe(true);
  expect(remove.hidden).toBe(true);
  await suspend.onclick();
  await remove.onclick();
  expect(accountService.updateAccountStatus).not.toHaveBeenCalled();
});

test.each([
  ['suspended', true, 'Restore Registration', 'pending'],
  ['suspended', false, 'Unban Account', 'active'],
  ['deleted', true, 'Restore Registration', 'pending'],
  ['deleted', false, 'Restore Account', 'active'],
])('%s account uses the appropriate restore action (%s)', async (currentStatus, canRestoreRegistration, label, status) => {
  accountService.updateAccountStatus.mockResolvedValue(true);
  const { suspend, remove } = actions({ ...profile, status: currentStatus, canRestoreRegistration }, admin);
  const button = currentStatus === 'deleted' ? remove : suspend;
  if (currentStatus === 'suspended' && canRestoreRegistration) {
    expect(remove.hidden).toBe(true);
    await remove.onclick();
    expect(accountService.updateAccountStatus).not.toHaveBeenCalled();
  }
  expect(button.textContent).toContain(label);
  const operation = button.onclick();
  document.querySelector('.system-dialog__button--primary').click();
  await operation;
  expect(accountService.updateAccountStatus).toHaveBeenCalledWith('CODE', 'user', status);
});

test('deletion needs confirmation and prevents duplicate mutations', async () => {
  const { suspend, remove, reload } = actions(profile, admin);
  let confirmation = remove.onclick();
  document.querySelector('.system-dialog__button--secondary').click();
  await confirmation; expect(accountService.updateAccountStatus).not.toHaveBeenCalled();
  let resolve;
  accountService.updateAccountStatus.mockImplementation(() => new Promise(r => { resolve = r; }));
  const operation = remove.onclick();
  document.querySelector('.system-dialog__button--primary').click();
  await Promise.resolve();
  await remove.onclick(); await suspend.onclick();
  expect(accountService.updateAccountStatus).toHaveBeenCalledTimes(1);
  expect(accountService.updateAccountStatus).toHaveBeenCalledWith('CODE', 'user', 'deleted');
  resolve(true); await operation; expect(reload).toHaveBeenCalledTimes(1);
});

test('read-only staff and self cannot mutate; deleted accounts can be restored', async () => {
  for (const session of [{ role: 'Dispatcher', loginType: 'STAFF' }, { ...admin, userId: 'user' }]) {
    const { suspend, remove } = actions(profile, session);
    expect(suspend.hidden).toBe(true); expect(remove.hidden).toBe(true);
    await remove.onclick(); expect(accountService.updateAccountStatus).not.toHaveBeenCalled();
  }
  accountService.updateAccountStatus.mockResolvedValue(true);
  const { suspend, remove } = actions({ ...profile, status: 'deleted' }, admin);
  expect(suspend.hidden).toBe(true); expect(remove.textContent).toContain('Restore');
  const restore = remove.onclick();
  document.querySelector('.system-dialog__button--primary').click();
  await restore; expect(accountService.updateAccountStatus).toHaveBeenCalledWith('CODE', 'user', 'active');
});
