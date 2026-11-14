import { violationBehaviorService } from "../services/violationBehaviorService.js";

const severityLabels = Object.freeze({
  low: "Low",
  medium: "Medium",
  high: "High",
  critical: "Critical",
});

const behaviorAudiencePrefixes = Object.freeze({
  customer: "CUSTOMER",
  supporter: "SUPPORTER",
  general: "GENERAL",
});

export function splitBehaviorCode(behaviorCode, fallbackAudience = "customer") {
  const normalized = String(behaviorCode ?? "").trim().toUpperCase();
  for (const [audience, prefix] of Object.entries(behaviorAudiencePrefixes)) {
    const marker = `${prefix}_`;
    if (normalized.startsWith(marker)) {
      return { audience, code: normalized.slice(marker.length) };
    }
  }
  return { audience: fallbackAudience, code: normalized };
}

export function composeBehaviorCode(audience, code) {
  const prefix = behaviorAudiencePrefixes[audience];
  if (!prefix) throw new Error("Select a valid behavior audience.");
  const parsed = splitBehaviorCode(code, audience);
  if (!parsed.code) throw new Error("Enter the behavior-specific code.");
  return `${prefix}_${parsed.code}`;
}

export function mountViolationBehaviorPage(root, { canManage = false } = {}) {
  if (!root || root.dataset.violationBehaviorMounted === "true") return;
  root.dataset.violationBehaviorMounted = "true";
  const documentRef = root.ownerDocument;
  const audienceTabs = [...root.querySelectorAll("[data-audience]")];
  const editor = root.querySelector("[data-editor]");
  const editorForm = root.querySelector("[data-editor-form]");
  const deleteDialog = root.querySelector("[data-delete-dialog]");
  const tableBody = root.querySelector("[data-behavior-rows]");
  const feedback = root.querySelector("[data-feedback]");
  const pageLabel = root.querySelector("[data-page-label]");
  const previousButton = root.querySelector("[data-page-previous]");
  const nextButton = root.querySelector("[data-page-next]");
  const submitButton = editorForm.querySelector('button[type="submit"]');
  const deleteButton = deleteDialog.querySelector("[data-confirm-delete]");
  const codePreview = editor.querySelector("[data-behavior-code-preview]");
  let currentPage = 1;
  let totalPages = 1;
  let editingId = null;
  let deletingBehavior = null;
  let loadSequence = 0;
  let currentAudience = "customer";

  root.querySelector("[data-role-label]").textContent = canManage
    ? "Rule enforcement"
    : "Community rules";
  root.querySelector("[data-page-title]").textContent = canManage
    ? "Violation behaviors"
    : "Violation Behaviors";
  root.querySelector("[data-page-description]").textContent = canManage
    ? "Manage community rule definitions."
    : "Active community rules.";
  if (!canManage) {
    root.querySelector("[data-create]").hidden = true;
  }

  function showFeedback(message, kind = "info") {
    feedback.textContent = message;
    feedback.dataset.kind = kind;
    feedback.hidden = !message;
    if (kind === "error") feedback.focus();
  }

  function updateListDescription() {
    root.querySelector("[data-list-description]").textContent = currentAudience === "general"
      ? "Rules for everyone."
      : `${currentAudience[0].toUpperCase()}${currentAudience.slice(1)} rules.`;
  }

  function renderMessageRow(message) {
    const row = documentRef.createElement("tr");
    const cell = documentRef.createElement("td");
    cell.colSpan = 6;
    cell.className = "behavior-table__message";
    cell.textContent = message;
    row.append(cell);
    tableBody.replaceChildren(row);
  }

  function actionButton(label, className, handler) {
    const button = documentRef.createElement("button");
    button.type = "button";
    button.className = className;
    button.textContent = label;
    button.addEventListener("click", handler);
    return button;
  }

  function textCell(value) {
    const cell = documentRef.createElement("td");
    cell.textContent = value;
    return cell;
  }

  function renderRows(items) {
    if (items.length === 0) {
      renderMessageRow("No violation behaviors match the current filters.");
      return;
    }

    const rows = items.map((behavior) => {
      const row = documentRef.createElement("tr");
      row.append(textCell(behavior.behaviorCode));
      row.append(textCell(behavior.behaviorName));

      const severityCell = documentRef.createElement("td");
      const severity = documentRef.createElement("span");
      severity.className = `behavior-badge behavior-badge--${behavior.severity}`;
      severity.textContent = severityLabels[behavior.severity] ?? behavior.severity;
      severityCell.append(severity);
      row.append(severityCell);

      const descriptionCell = textCell(behavior.description);
      descriptionCell.className = "behavior-table__description";
      row.append(descriptionCell);

      const statusCell = documentRef.createElement("td");
      const status = documentRef.createElement("span");
      status.className = behavior.isActive
        ? "behavior-status behavior-status--active"
        : "behavior-status behavior-status--inactive";
      status.textContent = behavior.isActive ? "Active" : "Inactive";
      statusCell.append(status);
      row.append(statusCell);

      const actions = documentRef.createElement("td");
      actions.className = "behavior-table__actions";
      if (canManage) {
        const actionGroup = documentRef.createElement("div");
        actionGroup.className = "behavior-table__action-group";
        actionGroup.append(
          actionButton("Edit", "behavior-action", () => openEditor(behavior)),
          actionButton("Delete", "behavior-action behavior-action--danger", () => openDelete(behavior)),
        );
        actions.append(actionGroup);
      } else {
        actions.textContent = "View only";
      }
      row.append(actions);
      return row;
    });
    tableBody.replaceChildren(...rows);
  }

  function queryParams() {
    return {
      audience: currentAudience,
      pageNumber: currentPage,
      pageSize: 10,
    };
  }

  async function load() {
    const sequence = ++loadSequence;
    renderMessageRow("Loading behaviors...");
    showFeedback("");
    try {
      const result = await violationBehaviorService.list(queryParams());
      if (sequence !== loadSequence) return;
      currentPage = result.pageNumber;
      totalPages = Math.max(1, result.totalPages || 1);
      pageLabel.textContent = `Page ${currentPage} of ${totalPages} · ${result.totalItems} total`;
      previousButton.disabled = currentPage <= 1;
      nextButton.disabled = currentPage >= totalPages;
      renderRows(result.items);
    } catch (error) {
      if (sequence !== loadSequence) return;
      renderMessageRow("Could not load violation behaviors.");
      showFeedback(error.message || "Could not load violation behaviors.", "error");
    }
  }

  function openEditor(behavior = null) {
    editingId = behavior?.behaviorId ?? null;
    editorForm.reset();
    editor.querySelector("[data-editor-title]").textContent = editingId
      ? "Edit behavior"
      : "Create behavior";
    const responseActorType = behavior?.targetActorType?.toLowerCase();
    const fallbackAudience = behaviorAudiencePrefixes[responseActorType]
      ? responseActorType
      : currentAudience;
    const codeParts = splitBehaviorCode(behavior?.behaviorCode, fallbackAudience);
    editorForm.elements.targetActorType.value = codeParts.audience;
    editorForm.elements.behaviorCode.value = codeParts.code;
    editorForm.elements.behaviorName.value = behavior?.behaviorName ?? "";
    editorForm.elements.description.value = behavior?.description ?? "";
    editorForm.elements.severity.value = behavior?.severity ?? "medium";
    editorForm.elements.isActive.checked = behavior?.isActive ?? true;
    editor.querySelector("[data-editor-error]").textContent = "";
    updateCodePreview();
    editor.showModal();
    editorForm.elements.behaviorCode.focus();
  }

  function closeEditor() {
    if (!submitButton.disabled) editor.close();
  }

  function editorPayload() {
    return {
      behaviorCode: composeBehaviorCode(
        editorForm.elements.targetActorType.value,
        editorForm.elements.behaviorCode.value,
      ),
      behaviorName: editorForm.elements.behaviorName.value,
      description: editorForm.elements.description.value,
      severity: editorForm.elements.severity.value,
      targetActorType: editorForm.elements.targetActorType.value.toUpperCase(),
      isActive: editorForm.elements.isActive.checked,
    };
  }

  function updateCodePreview() {
    try {
      codePreview.textContent = composeBehaviorCode(
        editorForm.elements.targetActorType.value,
        editorForm.elements.behaviorCode.value || "CODE",
      );
    } catch {
      codePreview.textContent = "Select an audience and enter a code";
    }
  }

  async function saveBehavior(event) {
    event.preventDefault();
    if (submitButton.disabled || !editorForm.reportValidity()) return;
    const errorElement = editor.querySelector("[data-editor-error]");
    let payload;
    try {
      payload = editorPayload();
    } catch (error) {
      errorElement.textContent = error.message;
      errorElement.focus();
      return;
    }
    submitButton.disabled = true;
    errorElement.textContent = "";
    try {
      if (editingId) {
        await violationBehaviorService.update(editingId, payload);
      } else {
        await violationBehaviorService.create(payload);
        currentPage = 1;
      }
      const successMessage = editingId
        ? "Behavior updated."
        : "Behavior created.";
      currentAudience = editorForm.elements.targetActorType.value;
      currentPage = 1;
      for (const tab of audienceTabs) {
        tab.setAttribute("aria-selected", String(tab.dataset.audience === currentAudience));
      }
      updateListDescription();
      editor.close();
      await load();
      showFeedback(successMessage, "success");
    } catch (error) {
      errorElement.textContent = error.message || "Could not save the violation behavior.";
      errorElement.focus();
    } finally {
      submitButton.disabled = false;
    }
  }

  function openDelete(behavior) {
    deletingBehavior = behavior;
    deleteDialog.querySelector("[data-delete-name]").textContent =
      `${behavior.behaviorCode} — ${behavior.behaviorName}`;
    deleteDialog.querySelector("[data-delete-error]").textContent = "";
    deleteDialog.showModal();
    deleteButton.focus();
  }

  async function confirmDelete() {
    if (!deletingBehavior || deleteButton.disabled) return;
    const errorElement = deleteDialog.querySelector("[data-delete-error]");
    deleteButton.disabled = true;
    errorElement.textContent = "";
    try {
      const result = await violationBehaviorService.delete(deletingBehavior.behaviorId);
      deleteDialog.close();
      deletingBehavior = null;
      await load();
      showFeedback(result.message || (
        result.action === "deactivated"
          ? "Behavior deactivated."
          : "Behavior deleted."
      ), "success");
    } catch (error) {
      errorElement.textContent = error.message || "Could not delete the violation behavior.";
      errorElement.focus();
    } finally {
      deleteButton.disabled = false;
    }
  }

  root.querySelector("[data-create]").addEventListener("click", () => openEditor());
  editorForm.elements.targetActorType.addEventListener("change", updateCodePreview);
  editorForm.elements.behaviorCode.addEventListener("input", updateCodePreview);
  root.querySelector("[data-editor-cancel]").addEventListener("click", closeEditor);
  root.querySelector("[data-delete-cancel]").addEventListener("click", () => deleteDialog.close());
  deleteButton.addEventListener("click", confirmDelete);
  editorForm.addEventListener("submit", saveBehavior);
  for (const tab of audienceTabs) {
    tab.addEventListener("click", () => {
      currentAudience = tab.dataset.audience;
      currentPage = 1;
      for (const item of audienceTabs) {
        item.setAttribute("aria-selected", String(item === tab));
      }
      updateListDescription();
      void load();
    });
  }
  previousButton.addEventListener("click", () => {
    if (currentPage <= 1) return;
    currentPage--;
    void load();
  });
  nextButton.addEventListener("click", () => {
    if (currentPage >= totalPages) return;
    currentPage++;
    void load();
  });

  let realtimeReloadTimer = null;
  const scheduleRealtimeReload = () => {
    if (realtimeReloadTimer !== null) window.clearTimeout(realtimeReloadTimer);
    realtimeReloadTimer = window.setTimeout(() => void load(), 150);
  };
  document.addEventListener("sos:violation-catalog-changed", scheduleRealtimeReload);
  document.addEventListener("sos:credibility-catalog-sync", scheduleRealtimeReload);
  window.addEventListener("pagehide", () => {
    if (realtimeReloadTimer !== null) window.clearTimeout(realtimeReloadTimer);
    document.removeEventListener("sos:violation-catalog-changed", scheduleRealtimeReload);
    document.removeEventListener("sos:credibility-catalog-sync", scheduleRealtimeReload);
  }, { once: true });

  void load();
}
