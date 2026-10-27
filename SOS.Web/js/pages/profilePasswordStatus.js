export function mountProfilePasswordStatus(status) {
  const notice = document.getElementById('passwordSetupNotice');
  const description = document.getElementById('passwordDescription');
  try {
    if (typeof status?.hasPassword !== 'boolean' || typeof status?.isGoogleLinked !== 'boolean') throw new Error('Could not determine password status. Please reload your profile.');
    notice.hidden = status.hasPassword || !status.isGoogleLinked;
    description.textContent = status.hasPassword ? 'Password is configured for this account.' : 'No account password has been configured.';
  } catch (error) {
    description.textContent = error.message || 'Could not load password status. Open Change Password to retry.';
  }
}
