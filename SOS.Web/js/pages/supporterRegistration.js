import { supporterRegistrationService as service } from '../services/supporterRegistrationService.js';

export function mountSupporterRegistration(root = document) {
  const button = root.getElementById('registerSupporter');
  if (!button) return;
  const dialog = root.getElementById('supporterRegistrationDialog');
  const form = root.getElementById('supporterRegistrationForm');
  const message = root.getElementById('supporterRegistrationMessage');
  const status = root.getElementById('supporterRegistrationStatus');
  const reason = root.getElementById('supporterRegistrationReason');
  const submit = root.getElementById('supporterRegistrationSubmit');
  const verify = root.getElementById('supporterRegistrationVerify');
  const field = root.getElementById('supporterRegistrationField');
  const refresh = root.getElementById('supporterRegistrationRefresh');
  let loading = false, submitting = false, state = null, generation = 0, disposed = false;

  function updateControls() {
    submit.disabled = loading || submitting || !state?.canApply;
    reason.disabled = loading || submitting;
    refresh.disabled = loading || submitting;
    // Closing the dialog never cancels a submitted backend operation.
    button.disabled = submitting;
  }
  function closeDialog() {
    // Dismiss the native modal before resetting form controls; never wait for the API.
    dialog.close();
    generation++;
    loading = false;
    state = null;
    reason.value = '';
    status.textContent = '';
    status.hidden = true;
    updateControls();
  }
  async function load() {
    const request = ++generation;
    state = null;
    loading = true;
    field.hidden = submit.hidden = verify.hidden = status.hidden = true;
    status.textContent = '';
    updateControls();
    message.textContent = 'Loading application status...';
    try {
      const result = await service.state();
      if (disposed || request !== generation) return;
      state = result;
      verify.hidden = state.isEkycVerified;
      field.hidden = submit.hidden = !state.canApply;
      // Pending applications need only the notice below, not a duplicate detail paragraph.
      status.textContent = state.latest?.status === 'rejected' && state.latest.rejectionReason
        ? `Reason: ${state.latest.rejectionReason}` : '';
      status.hidden = !status.textContent;
      message.textContent = !state.isEkycVerified
        ? 'Verify your identity through eKYC before applying.'
        : state.role === 'Supporter'
          ? 'Your account is already a Supporter.'
          : state.latest?.status === 'pending'
            ? 'Your application has been submitted. Please wait for review.'
            : 'Your account remains a Customer until the application is approved.';
    } catch (e) {
      if (!disposed && request === generation) message.textContent = e.message;
    } finally {
      if (!disposed && request === generation) {
        loading = false;
        updateControls();
      }
    }
  }
  button.addEventListener('click', () => {
    if (disposed || submitting || dialog.open) return;
    dialog.showModal();
    void load();
  });
  root.getElementById('supporterRegistrationClose').addEventListener('click', closeDialog);
  dialog.addEventListener('cancel', e => { e.preventDefault(); closeDialog(); });
  refresh.addEventListener('click', () => { if (!loading && !submitting) void load(); });
  form.addEventListener('submit', async e => {
    e.preventDefault();
    if (loading || submitting || !state?.canApply) return;
    const request = generation;
    submitting = true;
    updateControls();
    message.textContent = 'Submitting application...';
    try {
      await service.create(reason.value);
      if (disposed || request !== generation) return;
      reason.value = '';
      await load();
    } catch (e) {
      if (!disposed && request === generation) message.textContent = `${e.message} Refresh status before retrying.`;
    } finally {
      submitting = false;
      if (!disposed) updateControls();
    }
  });
  function cleanup() {
    disposed = true;
    closeDialog();
  }
  window.addEventListener('pagehide', cleanup, { once: true });
  root.addEventListener('sos:logout', cleanup, { once: true });
}
mountSupporterRegistration();
