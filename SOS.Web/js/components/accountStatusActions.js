import { accountService } from '../services/accountService.js';
import { confirmAction, showNotice } from './systemDialog.js';

export function mountAccountStatusActions(profile, type, session, root = document, reload = () => window.location.reload()) {
  const suspend = root.getElementById('btnToggleStatus');
  const remove = root.getElementById('btnDeleteAccount');
  const allowed = session.loginType === 'STAFF' && session.role === 'Administrator' && profile.id !== session.userId;
  const deleted = profile.status === 'deleted', suspended = profile.status === 'suspended';
  suspend.hidden = !allowed || deleted;
  remove.hidden = !allowed;
  suspend.dataset.action = suspended ? 'activate' : 'suspend';
  if (suspended) {
    suspend.replaceChildren();
    const icon = document.createElement('span'); icon.textContent = '✓'; icon.setAttribute('aria-hidden', 'true');
    suspend.append(icon, document.createTextNode('Unban Account'));
  }
  remove.dataset.action = deleted ? 'restore' : 'delete';
  remove.querySelector('span').textContent = deleted ? 'Restore Account' : 'Delete Account';
  let busy = false;
  async function update(status, message) {
    if (!allowed || busy) return;
    const destructive = status === 'deleted';
    const confirmed = await confirmAction({
      title: destructive ? 'Delete this account?' : status === 'suspended' ? 'Suspend this account?' : 'Restore account access?',
      message,
      detail: destructive
        ? 'The account will no longer be able to sign in. An administrator can restore it later.'
        : 'This change takes effect immediately and is recorded in the system activity log.',
      confirmLabel: destructive ? 'Delete account' : status === 'suspended' ? 'Suspend account' : 'Restore access',
      tone: destructive ? 'danger' : 'warning',
    });
    if (!confirmed || busy) return;
    busy = true; suspend.disabled = remove.disabled = true;
    try {
      await accountService.updateAccountStatus(profile.code, type, status);
      await showNotice({
        title: destructive ? 'Account deleted' : status === 'suspended' ? 'Account suspended' : 'Account restored',
        message: destructive
          ? 'The account can no longer sign in. It can be restored by an administrator.'
          : status === 'suspended'
            ? 'Account access has been suspended successfully.'
            : 'Account access has been restored successfully.',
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
  suspend.onclick = () => {
    if (deleted) return;
    return update(suspended ? 'active' : 'suspended', suspended
      ? 'Are you sure you want to unban this account?' : 'Are you sure you want to suspend this account?');
  };
  remove.onclick = () => update(deleted ? 'active' : 'deleted', deleted
    ? 'Are you sure you want to restore this account?' : 'Are you sure you want to delete this account?');
}
