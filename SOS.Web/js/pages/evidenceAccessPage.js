import { evidenceAccessService } from "../services/evidenceAccessService.js";

export function mountEvidenceAccessPage(root) {
  const $ = (selector, scope = root) => scope.querySelector(selector);
  const list = $("[data-request-list]");
  let requests = [];

  const format = (value) => value
    ? new Intl.DateTimeFormat("en-GB", { dateStyle: "medium", timeStyle: "short" }).format(new Date(value))
    : "—";
  const message = (error) => error?.status === 429
    ? `Rate limited. Try again in ${error.retryAfter || 60} seconds.`
    : error?.message || "The request could not be completed.";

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
        if (row.grant.permissions.includes("export")) {
          const actions = document.createElement("div"); actions.className = "evidence-actions";
          const button = document.createElement("button"); button.type = "button";
          button.className = "evidence-export-button";
          button.textContent = `Export Evidence Access (${row.evidenceIds.length})`;
          button.setAttribute("aria-label", `Export ${row.evidenceIds.length} Evidence records as one ZIP file`);
          const error = document.createElement("p"); error.className = "form-error"; error.hidden = true;
          button.addEventListener("click", () => void exportEvidenceAccess(row.grant, button, error));
          actions.append(button, error); card.append(actions);
        }
      }
      list.append(card);
    }
  }

  async function load() {
    $("[data-loading]").hidden = false;
    try { requests = await evidenceAccessService.viewAccesses(); render(); }
    catch (error) { $("[data-empty]").textContent = message(error); $("[data-empty]").hidden = false; }
    finally { $("[data-loading]").hidden = true; }
  }

  async function exportEvidenceAccess(grant, button, error) {
    const originalLabel = button.textContent;
    button.disabled = true;
    button.textContent = "Preparing ZIP...";
    error.hidden = true;
    try {
      const blob = await evidenceAccessService.exportAccess(grant.grantId);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = `evidence-access-${grant.grantId}.zip`;
      document.body.append(anchor);
      anchor.click();
      anchor.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 1_000);
    } catch (caught) {
      error.textContent = message(caught);
      error.hidden = false;
    } finally {
      button.disabled = false;
      button.textContent = originalLabel;
    }
  }

  $("[data-refresh]").addEventListener("click", () => void load());
  $("[data-status-filter]").addEventListener("change", render);
  document.addEventListener("sos:notification-received", (event) => {
    if (event.detail?.notificationType?.startsWith("evidence_access_")) void load();
  });
  void load();
}
