import { supporterRegistrationService as service } from '../services/supporterRegistrationService.js';
export function mountSupporterRegistration(root = document) {
  const button = root.getElementById('registerSupporter'); if (!button) return;
  const dialog = root.getElementById('supporterRegistrationDialog'), form = root.getElementById('supporterRegistrationForm');
  const message = root.getElementById('supporterRegistrationMessage'), status = root.getElementById('supporterRegistrationStatus');
  const reason = root.getElementById('supporterRegistrationReason'), submit = root.getElementById('supporterRegistrationSubmit');
  const verify = root.getElementById('supporterRegistrationVerify'), field = root.getElementById('supporterRegistrationField');
  let busy = false, state = null, generation = 0, disposed = false;
  function pending(value) { busy = value; submit.disabled = value || !state?.canApply; reason.disabled = value; }
  async function load() {
    const request = ++generation; state = null; pending(true); message.textContent = 'Loading application status...';
    try {
      const result = await service.state(); if (disposed || request !== generation) return;
      state = result; verify.hidden = state.isEkycVerified; field.hidden = submit.hidden = !state.canApply;
      status.textContent = state.latest ? `Application detail - ${state.latest.status === 'pending' ? 'Pending review' : state.latest.status === 'approved' ? 'Approved' : 'Rejected'}${state.latest.rejectionReason ? '. Reason: '+state.latest.rejectionReason : ''}${state.latest.reason ? '. Application reason: '+state.latest.reason : ''}${state.latest.submittedAt ? '. Submitted: '+new Date(state.latest.submittedAt).toLocaleString() : ''}${state.latest.reviewedAt ? '. Reviewed: '+new Date(state.latest.reviewedAt).toLocaleString() : ''}` : '';
      message.textContent = !state.isEkycVerified ? 'Verify your identity through eKYC before applying.' : state.role === 'Supporter' ? 'Your account is already a Supporter.' : state.latest?.status === 'pending' ? 'Your application has been submitted. Please wait for review.' : 'Your account remains a Customer until the application is approved.';
    } catch (e) { if (!disposed && request === generation) message.textContent = e.message; }
    finally { if (!disposed && request === generation) pending(false); }
  }
  button.addEventListener('click', () => { dialog.showModal(); void load(); });
  root.getElementById('supporterRegistrationClose').addEventListener('click', () => { if (!busy) { generation++; reason.value = ''; dialog.close(); } });
  dialog.addEventListener('cancel', e => { if (busy) e.preventDefault(); else { generation++; reason.value = ''; } });
  root.getElementById('supporterRegistrationRefresh').addEventListener('click', () => { if (!busy) void load(); });
  form.addEventListener('submit', async e => {
    e.preventDefault(); if (busy || !state?.canApply) return;
    const request = generation; pending(true); message.textContent = 'Submitting application...';
    try {
      await service.create(reason.value); if (disposed || request !== generation) return;
      reason.value = ''; await load();
    } catch (e) { if (!disposed && request === generation) message.textContent = `${e.message} Refresh status before retrying.`; }
    finally { if (!disposed) pending(false); }
  });
  function cleanup() { disposed = true; generation++; reason.value = ''; state = null; dialog.close(); }
  window.addEventListener('pagehide', cleanup, {once:true}); root.addEventListener('sos:logout', cleanup, {once:true});
}
mountSupporterRegistration();
