import { evidenceAccessService } from "../services/evidenceAccessService.js";

export function mountEvidenceAccessPage(root) {
  const $ = (selector, scope = root) => scope.querySelector(selector);
  const form = $("[data-request-form]");
  const list = $("[data-request-list]");
  const dialog = $("[data-evidence-dialog]", document);
  let requests = [];

  const format = (value) => value ? new Intl.DateTimeFormat("en-GB", { dateStyle: "medium", timeStyle: "short" }).format(new Date(value)) : "—";
  const message = (error) => error?.status === 429 ? `Rate limited. Try again in ${error.retryAfter || 60} seconds.` : error?.message || "The request could not be completed.";

  function render() {
    const status = $("[data-status-filter]").value;
    const rows = requests.filter((row) => !status || row.status === status);
    list.replaceChildren();
    $("[data-empty]").hidden = rows.length > 0;
    for (const row of rows) {
      const card = document.createElement("article"); card.className = "request-card";
      const header = document.createElement("header");
      const title = document.createElement("strong"); title.textContent = `User ${row.targetUserId}`;
      const badge = document.createElement("span"); badge.className = `status status--${row.status}`; badge.textContent = row.status;
      header.append(title, badge);
      const reason = document.createElement("p"); reason.textContent = row.reason;
      const meta = document.createElement("p"); meta.className = "request-meta";
      meta.textContent = `${row.permissions.join(" + ")} · ${row.evidenceIds.length} Evidence · requested ${format(row.createdAt)}`;
      card.append(header, reason, meta);
      if (row.grant?.status === "active") {
        const expiry = document.createElement("p"); expiry.className = "request-meta";
        expiry.textContent = `Grant expires ${format(row.grant.expiresAt)}`; card.append(expiry);
        const actions = document.createElement("div"); actions.className = "evidence-actions";
        row.evidenceIds.forEach((id, index) => {
          const button = document.createElement("button"); button.type = "button"; button.className = "button button--secondary";
          button.textContent = `Open Evidence ${index + 1}`; button.addEventListener("click", () => void openEvidence(row.grant, id)); actions.append(button);
        }); card.append(actions);
      }
      list.append(card);
    }
  }

  async function load() {
    $("[data-loading]").hidden = false;
    try { requests = await evidenceAccessService.requests(); render(); }
    catch (error) { $("[data-empty]").textContent = message(error); $("[data-empty]").hidden = false; }
    finally { $("[data-loading]").hidden = true; }
  }

  async function loadScope() {
    const target = form.elements.targetUserId.value.trim();
    if (!target) return form.elements.targetUserId.focus();
    const container = $("[data-evidence-options]"); container.textContent = "Loading…";
    try {
      const result = await evidenceAccessService.metadata(target, form.elements.targetSosRequestId.value.trim());
      container.replaceChildren();
      result.evidence.forEach((item) => {
        const label = document.createElement("label"); label.className = "scope-item";
        const input = document.createElement("input"); input.type = "checkbox"; input.name = "evidenceId"; input.value = item.evidenceId;
        const text = document.createElement("span"); text.textContent = `${item.evidenceId} · ${item.attachmentCount} file(s) · ${format(item.createdAt)}`;
        label.append(input, text); container.append(label);
      });
      if (!result.evidence.length) container.textContent = "No active Evidence found in this scope.";
    } catch (error) { container.textContent = message(error); }
  }

  async function submit(event) {
    event.preventDefault(); const errorBox = $("[data-form-error]"); errorBox.hidden = true;
    const permissions = [form.elements.view.checked && "view", form.elements.export.checked && "export"].filter(Boolean);
    const body = { targetUserId: form.elements.targetUserId.value.trim(), targetSosRequestId: form.elements.targetSosRequestId.value.trim() || null,
      reason: form.elements.reason.value.trim(), allEvidenceForSos: form.elements.allEvidenceForSos.checked,
      evidenceIds: [...form.querySelectorAll('input[name="evidenceId"]:checked')].map((item) => item.value), permissions };
    const submitButton = $("[data-submit]"); submitButton.disabled = true;
    try { await evidenceAccessService.create(body); form.reset(); $("[data-evidence-options]").innerHTML = "<p>Enter a User ID, then load metadata.</p>"; await load(); }
    catch (error) { errorBox.textContent = message(error); errorBox.hidden = false; }
    finally { submitButton.disabled = false; }
  }

  async function openEvidence(grant, evidenceId) {
    try {
      const canView = grant.permissions.includes("view");
      const item = canView
        ? await evidenceAccessService.evidence(grant.grantId, evidenceId)
        : await evidenceAccessService.exportManifest(grant.grantId, evidenceId);
      $("[data-detail-title]", dialog).textContent = canView ? item.title : "Evidence export";
      $("[data-detail-meta]", dialog).textContent = canView ? format(item.createdAt) : "Export-only permission";
      $("[data-detail-description]", dialog).textContent = canView ? (item.description || "No description") : "File contents can only be exported under this grant.";
      const attachments = $("[data-attachment-list]", dialog); attachments.replaceChildren();
      item.attachments.forEach((attachment) => {
        const row = document.createElement("div"); row.className = "attachment-row";
        const label = document.createElement("span"); label.textContent = `${attachment.mediaType} · ${Math.ceil(attachment.fileSizeBytes / 1024)} KB`;
        const actions = document.createElement("div");
        if (canView) { const view = document.createElement("button"); view.className = "button button--secondary"; view.textContent = "View";
          view.addEventListener("click", async () => { const url = URL.createObjectURL(await evidenceAccessService.viewAttachment(grant.grantId, evidenceId, attachment.attachmentId)); window.open(url, "_blank", "noopener"); window.setTimeout(() => URL.revokeObjectURL(url), 60_000); }); actions.append(view); }
        if (grant.permissions.includes("export")) { const exp = document.createElement("button"); exp.className = "button button--primary"; exp.textContent = "Export";
          exp.addEventListener("click", async () => { const url = URL.createObjectURL(await evidenceAccessService.exportAttachment(grant.grantId, evidenceId, attachment.attachmentId)); const a = document.createElement("a"); a.href = url; a.download = `${attachment.attachmentId}`; a.click(); URL.revokeObjectURL(url); }); actions.append(exp); }
        row.append(label, actions); attachments.append(row);
      }); dialog.showModal();
    } catch (error) { alert(message(error)); }
  }

  $("[data-load-scope]").addEventListener("click", () => void loadScope());
  $("[data-refresh]").addEventListener("click", () => void load());
  $("[data-status-filter]").addEventListener("change", render);
  form.addEventListener("submit", submit);
  $("[data-close]", dialog).addEventListener("click", () => dialog.close());
  document.addEventListener("sos:notification-received", (event) => { if (event.detail?.notificationType?.startsWith("evidence_access_")) void load(); });
  void load();
}
