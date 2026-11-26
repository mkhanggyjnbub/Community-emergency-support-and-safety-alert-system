import { penaltyAppealService } from "../services/penaltyAppealService.js";

export function mountPenaltyAppealDialog(root) {
  const dialog = root.getElementById("profilePenaltyAppealDialog");
  if (!dialog) return null;
  const form = dialog.querySelector("form");
  const summary = dialog.querySelector("[data-appeal-summary]");
  const feedback = dialog.querySelector("[data-appeal-feedback]");
  const reason = form.elements.reason;
  const submit = form.querySelector("[type=submit]");
  let version = 0;
  let saving = false;

  function render(item) {
    const labels = {
      available: "Open for appeal",
      pending: "Pending review",
      accepted: "Accepted",
      rejected: "Rejected",
      expired: "Appeal period expired",
    };
    const deadline = new Date(item.appealDeadline).toLocaleString();
    summary.textContent = `${item.violation} · ${labels[item.status] ?? item.status} · Deadline: ${deadline}`;
    feedback.textContent = [item.appealReason, item.reviewNote].filter(Boolean).join(" — ");
    form.hidden = !item.canAppeal;
    if (item.canAppeal) reason.focus();
  }

  async function open(id) {
    const current = ++version;
    form.reset();
    reason.setCustomValidity("");
    form.hidden = true;
    summary.textContent = "Loading penalty decision…";
    feedback.textContent = "";
    if (!dialog.open) dialog.showModal();
    try {
      const item = await penaltyAppealService.mineDetail(id);
      if (current !== version || !dialog.open) return;
      form.dataset.decisionId = id;
      render(item);
    } catch (error) {
      if (current !== version || !dialog.open) return;
      summary.textContent = "Could not load the penalty decision.";
      feedback.textContent = error.message || "Close and open the appeal again to retry.";
    }
  }

  dialog.querySelector("[data-appeal-close]").addEventListener("click", () => {
    if (!saving) dialog.close();
  });
  dialog.addEventListener("cancel", event => { if (saving) event.preventDefault(); });
  reason.addEventListener("input", () => reason.setCustomValidity(""));
  form.addEventListener("submit", async event => {
    event.preventDefault();
    if (saving || form.hidden) return;
    const value = reason.value.trim();
    reason.setCustomValidity(value.length < 5 ? "Enter at least 5 characters." : "");
    if (!form.reportValidity()) return;

    const current = version;
    saving = submit.disabled = true;
    feedback.textContent = "";
    try {
      const item = await penaltyAppealService.submitMine(form.dataset.decisionId, value);
      if (current !== version || !dialog.open) return;
      render(item);
      feedback.textContent = "Appeal submitted. You can reopen this decision to check its status.";
    } catch (error) {
      if (current === version && dialog.open)
        feedback.textContent = error.message || "Could not submit the appeal.";
    } finally {
      saving = submit.disabled = false;
    }
  });
  root.addEventListener("sos:logout", () => {
    version++;
    form.reset();
    summary.textContent = feedback.textContent = "";
    if (dialog.open) dialog.close();
  });
  return open;
}
