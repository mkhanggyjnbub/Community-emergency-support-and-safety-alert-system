import { penaltyAppealService } from "../services/penaltyAppealService.js";

export function bindRestoreDialog({ dialog, form, title, context, reason, feedback, submit, cancel, requestRestore, onRestored }) {
  const originalTitle = title.textContent;
  const originalMinimum = reason.minLength;
  const reasonLabel = form.querySelector('label[for="' + reason.id + '"]');
  const originalSubmit = submit.textContent;
  let selected;
  let version = 0;
  let saving = false;

  function setEditable(editable) {
    reason.hidden = reasonLabel.hidden = submit.hidden = !editable;
    reason.disabled = !editable;
    cancel.textContent = editable ? "Cancel" : "Close";
  }

  function showAppeal(item) {
    const statuses = { available: "Open for appeal", pending: "Pending review", accepted: "Accepted", rejected: "Rejected", expired: "Appeal period expired" };
    context.textContent = [item.violation, statuses[item.status] ?? item.status,
      item.appealDeadline && new Date(item.appealDeadline).toLocaleString()].filter(Boolean).join(" · ");
    feedback.classList.remove("profile-credibility__feedback");
    feedback.textContent = [item.appealReason, item.reviewNote].filter(Boolean).join(" — ");
    setEditable(item.canAppeal);
    if (item.canAppeal) reason.focus();
  }

  async function open(item) {
    if (saving) return;
    const current = ++version;
    selected = item;
    const appeal = item.penaltyAppealId;
    title.textContent = appeal ? "Penalty appeal" : originalTitle;
    context.textContent = appeal ? "Loading penalty decision…" : `${item.pointDelta} points · ${item.reason}`;
    reason.value = "";
    reason.minLength = appeal ? 5 : originalMinimum;
    reason.setCustomValidity("");
    submit.textContent = appeal ? "Submit appeal" : originalSubmit;
    feedback.classList.remove("profile-credibility__feedback");
    feedback.textContent = "";
    setEditable(!appeal);
    if (!dialog.open) dialog.showModal();
    if (!appeal) { reason.focus(); return; }
    try {
      const decision = await penaltyAppealService.mineDetail(appeal);
      if (current === version && dialog.open) showAppeal(decision);
    } catch (error) {
      if (current !== version || !dialog.open) return;
      context.textContent = "Could not load the penalty decision.";
      feedback.classList.add("profile-credibility__feedback");
      feedback.textContent = error.message || "Please try again.";
    }
  }

  cancel.addEventListener("click", () => { if (!saving) dialog.close(); });
  dialog.addEventListener("cancel", event => { if (saving) event.preventDefault(); });
  reason.addEventListener("input", () => reason.setCustomValidity(""));
  form.addEventListener("submit", async event => {
    event.preventDefault();
    if (!selected || saving || reason.disabled) return;
    const value = reason.value.trim();
    reason.setCustomValidity(value.length < reason.minLength ? `Enter at least ${reason.minLength} characters.` : "");
    if (!form.reportValidity()) return;
    const current = version;
    saving = submit.disabled = true;
    feedback.classList.remove("profile-credibility__feedback");
    feedback.textContent = "Submitting request…";
    try {
      if (selected.penaltyAppealId) {
        const result = await penaltyAppealService.submitMine(selected.penaltyAppealId, value);
        if (current === version && dialog.open) showAppeal(result);
      } else {
        await requestRestore(selected, value);
        if (current === version && dialog.open) {
          dialog.close();
          await onRestored();
        }
      }
    } catch (error) {
      if (current === version && dialog.open) {
        feedback.classList.add("profile-credibility__feedback");
        feedback.textContent = error.message || "Unable to submit the request.";
      }
    } finally {
      saving = submit.disabled = false;
    }
  });
  dialog.ownerDocument.addEventListener("sos:logout", () => {
    version++;
    selected = null;
    reason.value = feedback.textContent = "";
    if (dialog.open) dialog.close();
  }, { once: true });
  return open;
}
