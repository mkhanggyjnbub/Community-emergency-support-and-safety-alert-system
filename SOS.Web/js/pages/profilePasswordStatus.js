import { authService } from '../services/authService.js';

export async function mountProfilePasswordStatus() {
  const notice = document.getElementById('passwordSetupNotice');
  const description = document.getElementById('passwordDescription');
  try {
    const status = await authService.getPasswordStatus();
    notice.hidden = status.hasPassword || !status.isGoogleLinked;
    description.textContent = status.hasPassword ? 'Password is configured for this account.' : 'No account password has been configured.';
  } catch (error) {
    description.textContent = error.message || 'Could not load password status. Open Change Password to retry.';
  }
}
