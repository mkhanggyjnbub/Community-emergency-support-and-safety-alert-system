import { accountService } from '../services/accountService.js';
import { confirmAction, showNotice } from './systemDialog.js';

export function mountAccountStatusActions(profile, type, session, root = document, reload = () => window.location.reload()) {
  const suspend = root.getElementById('btnToggleStatus');
  const remove = root.getElementById('btnDeleteAccount');
  const allowed = session.loginType === 'STAFF' && session.role === 'Administrator' && profile.id !== session.userId;
  const deleted = profile.status === 'deleted', suspended = profile.status === 'suspended';
  const pending = profile.status === 'pending';
  const restoreRegistration = (suspended || deleted) && profile.canRestoreRegistration;
  suspend.hidden = !allowed || deleted || pending;
  remove.hidden = !allowed || pending || (suspended && restoreRegistration);
  suspend.dataset.action = suspended ? (restoreRegistration ? 'restore-registration' : 'activate') : 'suspend';
  if (suspended) {
    suspend.replaceChildren();
    const icon = document.createElement('span'); icon.textContent = '✓'; icon.setAttribute('aria-hidden', 'true');
    suspend.append(icon, document.createTextNode(restoreRegistration ? 'Restore Registration' : 'Unban Account'));
  }
  remove.dataset.action = deleted ? (restoreRegistration ? 'restore-registration' : 'restore') : 'delete';
  remove.querySelector('span').textContent = deleted
    ? (restoreRegistration ? 'Restore Registration' : 'Restore Account')
    : 'Delete Account';
  let busy = false;
  async function update(status, message) {
    if (!allowed || busy) return;
    const destructive = status === 'deleted';
    const pending = status === 'pending';
    const confirmed = await confirmAction({
      title: destructive ? 'Delete this account?' : status === 'suspended' ? 'Suspend this account?' : pending ? 'Restore registration?' : 'Restore account access?',
      message,
      detail: destructive
        ? 'The account will no longer be able to sign in. An administrator can restore it later.'
        : 'This change takes effect immediately and is recorded in the system activity log.',
      confirmLabel: destructive ? 'Delete account' : status === 'suspended' ? 'Suspend account' : pending ? 'Restore registration' : 'Restore access',
      tone: destructive ? 'danger' : 'warning',
    });
    if (!confirmed || busy) return;
    busy = true; suspend.disabled = remove.disabled = true;
    try {
      await accountService.updateAccountStatus(profile.code, type, status);
      await showNotice({
        title: destructive ? 'Account deleted' : status === 'suspended' ? 'Account suspended' : pending ? 'Registration restored' : 'Account restored',
        message: destructive
          ? 'The account can no longer sign in. It can be restored by an administrator.'
          : status === 'suspended'
            ? 'Account access has been suspended successfully.'
            : pending ? 'The user can request a new code to verify their email.' : 'Account access has been restored successfully.',
        tone: 'success',
      });
      reload();
    } catch (error) {
      void showNotice({
        title: 'Account update failed',
        message: error.message || 'Could not update this account. Please try again.',
        tone: 'danger',
      });
    }
    finally { busy = false; suspend.disabled = remove.disabled = false; }
  }
  function restorePendingRegistration() {
    return update('pending', 'Allow the user to resume registration by verifying their email?');
  }
  suspend.onclick = () => {
    if (suspend.hidden) return;
    if (restoreRegistration) return restorePendingRegistration();
    return update(suspended ? 'active' : 'suspended', suspended
      ? 'Are you sure you want to unban this account?' : 'Are you sure you want to suspend this account?');
  };
  remove.onclick = () => {
    if (remove.hidden) return;
    if (restoreRegistration && deleted) return restorePendingRegistration();
    return update(deleted ? 'active' : 'deleted', deleted
      ? 'Are you sure you want to restore this account?' : 'Are you sure you want to delete this account?');
  };
}
