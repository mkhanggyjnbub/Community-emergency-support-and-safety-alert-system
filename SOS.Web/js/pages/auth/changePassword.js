import { authService, loginPage } from "../../services/authService.js";
import { storage } from "../../utils/storage.js";
import { showNotice } from "../../components/systemDialog.js";

export async function mountChangePassword(form) {
  if (!form) return;
  const submit = form.querySelector('button[type="submit"]');
  const oldPassword = form.querySelector('#oldPassword');
  const group = oldPassword.closest('.form-group');
  const feedback = document.getElementById('passwordFeedback');
  const retry = document.getElementById('retryPasswordStatus');
  let status = null;
  let submitting = false;
  async function loadStatus() {
    status = null;
    submit.disabled = true;
    retry.hidden = true;
    feedback.textContent = 'Checking password status…';
    try {
      status = await authService.getPasswordStatus();
      group.hidden = !status.hasPassword;
      oldPassword.required = status.hasPassword;
      oldPassword.disabled = !status.hasPassword;
      feedback.textContent = status.hasPassword ? '' : 'Your account does not have a password. Enter and confirm a new password to add one.';
      submit.disabled = false;
    } catch (error) {
      feedback.textContent = error.message;
      retry.hidden = false;
    }
  }
  retry.addEventListener('click', loadStatus);
  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    if (!status || submitting) return;
    submitting = true;
    submit.disabled = true;
    const loginType = storage.get('authLoginType');
    try {
      await authService.changePassword({
        oldPassword: status.hasPassword ? oldPassword.value : '',
        newPassword: form.querySelector('#newPassword').value,
        confirmPassword: form.querySelector('#confirmPassword').value,
      });
      await showNotice({ title: 'Password updated', message: 'Please sign in again with your new password.', tone: 'success' });
      window.location.assign(loginPage(loginType));
    } catch (error) {
      feedback.textContent = error.message || 'Unable to update password.';
      submitting = false;
      submit.disabled = false;
    }
  });
  await loadStatus();
}
