import { accountService } from '../services/accountService.js';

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
    if (!allowed || busy || !window.confirm(message)) return;
    busy = true; suspend.disabled = remove.disabled = true;
    try {
      await accountService.updateAccountStatus(profile.code, type, status);
      reload();
    } catch (error) { window.alert(error.message || 'Could not update this account. Please try again.'); }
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
