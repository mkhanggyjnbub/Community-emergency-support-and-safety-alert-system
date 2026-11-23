import { supporterRegistrationService as service } from '../services/supporterRegistrationService.js';
import { credibilityService } from '../services/credibilityService.js';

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
  const credibilityLink = root.getElementById('supporterRegistrationCredibilityLink');
  let loading = false, submitting = false, state = null, access = null, accessScore = null, generation = 0, disposed = false;

  function restrictionMessage() {
    if (!access) return 'Unable to verify Supporter registration access. Check your connection and try again.';
    const required = Number(access?.requiredScore);
    const score = accessScore == null ? Number.NaN : Number(accessScore);
    const requiredText = Number.isFinite(required) && required > 0
      ? ` This action requires at least ${required} credibility points.`
      : '';
    const scoreText = Number.isFinite(score) ? ` Current score: ${score}.` : '';
    return `You cannot verify your identity for a Supporter application at your current credibility level.${requiredText}${scoreText}`;
  }

  function updateControls() {
    const accessAllowed = access?.isAllowed === true;
    submit.disabled = loading || submitting || !state?.canApply || !accessAllowed;
    reason.disabled = loading || submitting || !accessAllowed;
    verify.setAttribute('aria-disabled', String(loading || !accessAllowed));
    if (credibilityLink) credibilityLink.hidden = accessAllowed;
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
  async function load(background = false) {
    const request = ++generation;
    if (!background) state = null;
    loading = true;
    if (!background) field.hidden = submit.hidden = verify.hidden = status.hidden = true;
    status.textContent = '';
    updateControls();
    if (!background) message.textContent = 'Loading application status...';
    try {
      const [result, accessStatus] = await Promise.all([
        service.state(),
        credibilityService.getAccess().catch(() => null),
      ]);
      if (disposed || request !== generation) return;
      state = result;
      access = accessStatus?.features?.find((item) => item.featureCode === 'SUPPORTER_REGISTER') ?? null;
      accessScore = accessStatus?.score ?? null;
      verify.hidden = state.isEkycVerified;
      field.hidden = submit.hidden = !state.canApply;
      // Pending applications need only the notice below, not a duplicate detail paragraph.
      status.textContent = state.latest?.status === 'rejected' && state.latest.rejectionReason
        ? `Reason: ${state.latest.rejectionReason}` : '';
      status.hidden = !status.textContent;
      message.textContent = !accessStatus || !access
        ? 'Unable to verify Supporter registration access. Check your connection and try again.'
        : access.isAllowed === false
        ? `Supporter registration requires ${access.requiredScore} credibility points. Current score: ${accessStatus.score}.`
        : !state.isEkycVerified
        ? 'Verify your identity through eKYC before applying.'
        : state.role === 'Supporter'
          ? 'Your account is already a Supporter.'
          : state.latest?.status === 'pending'
            ? 'Your application has been submitted. Please wait for review.'
            : state.eligibilityMessage
              ? state.eligibilityMessage
              : state.applicationType === 'reinstatement'
                ? 'You can submit a request to restore your Supporter access.'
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
  verify.addEventListener('click', event => {
    if (!loading && access?.isAllowed === true) return;
    event.preventDefault();
    if (access?.isAllowed === false) {
      const warning = restrictionMessage();
      message.textContent = warning;
      window.alert(warning);
    }
  });
  root.getElementById('supporterRegistrationClose').addEventListener('click', closeDialog);
  dialog.addEventListener('cancel', e => { e.preventDefault(); closeDialog(); });
  form.addEventListener('submit', async e => {
    e.preventDefault();
    if (loading || submitting || !state?.canApply || access?.isAllowed !== true) return;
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
      if (!disposed && request === generation) message.textContent = `${e.message} Close and reopen this dialog to check the application before retrying.`;
    } finally {
      submitting = false;
      if (!disposed) updateControls();
    }
  });
  let timer, dirty = false;
  function queueUpdate() {
    if (disposed || !dialog.open) return;
    dirty = true; clearTimeout(timer);
    timer = setTimeout(async function flush() {
      if (disposed || !dialog.open) return;
      if (loading || submitting) { timer = setTimeout(flush, 250); return; }
      dirty = false;
      await load(true);
      if (dirty) queueUpdate();
    }, 250);
  }
  function visible() { if (root.visibilityState === 'visible') queueUpdate(); }
  root.addEventListener('sos:supporter-registration-changed', queueUpdate);
  root.addEventListener('sos:supporter-registration-sync', queueUpdate);
  root.addEventListener('sos:credibility-changed', queueUpdate);
  root.addEventListener('visibilitychange', visible);
  function cleanup() {
    clearTimeout(timer);
    root.removeEventListener('sos:supporter-registration-changed', queueUpdate);
    root.removeEventListener('sos:supporter-registration-sync', queueUpdate);
    root.removeEventListener('sos:credibility-changed', queueUpdate);
    root.removeEventListener('visibilitychange', visible);
    disposed = true;
    closeDialog();
  }
  window.addEventListener('pagehide', cleanup, { once: true });
  root.addEventListener('sos:logout', cleanup, { once: true });
}
mountSupporterRegistration();
