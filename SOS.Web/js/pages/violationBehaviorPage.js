import { violationBehaviorService } from "../services/violationBehaviorService.js";

const severityLabels = Object.freeze({
  low: "Low",
  medium: "Medium",
  high: "High",
  critical: "Critical",
});

export function mountViolationBehaviorPage(root, { canManage = false } = {}) {
  const documentRef = root.ownerDocument;
  const filterForm = root.querySelector("[data-filter-form]");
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
  let currentPage = 1;
  let totalPages = 1;
  let editingId = null;
  let deletingBehavior = null;
  let loadSequence = 0;

  root.querySelector("[data-role-label]").textContent = canManage
    ? "Administrator · Rule enforcement"
    : "Customer / Supporter · Community rules";
  root.querySelector("[data-page-title]").textContent = canManage
    ? "Violation Behavior Management"
    : "Violation Behaviors";
  root.querySelector("[data-page-description]").textContent = canManage
    ? "Define the behaviors the system recognizes as user violations."
    : "Review active behavior definitions used by the community safety system.";
  if (!canManage) {
    root.querySelector("[data-create]").hidden = true;
    const statusSelect = filterForm.elements.isActive;
    statusSelect.value = "true";
    statusSelect.disabled = true;
    statusSelect.closest("label").hidden = true;
  }

  function showFeedback(message, kind = "info") {
    feedback.textContent = message;
    feedback.dataset.kind = kind;
    feedback.hidden = !message;
    if (kind === "error") feedback.focus();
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
        actions.append(
          actionButton("Edit", "btn behavior-action", () => openEditor(behavior)),
          actionButton("Delete", "btn behavior-action behavior-action--danger", () => openDelete(behavior)),
        );
      } else {
        actions.textContent = "View only";
      }
      row.append(actions);
      return row;
    });
    tableBody.replaceChildren(...rows);
  }

  function queryParams() {
    const data = new FormData(filterForm);
    return {
      search: String(data.get("search") ?? "").trim(),
      severity: String(data.get("severity") ?? ""),
      isActive: String(data.get("isActive") ?? ""),
      pageNumber: currentPage,
      pageSize: 10,
    };
  }

  async function load() {
    const sequence = ++loadSequence;
    renderMessageRow("Loading violation behaviors...");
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
      ? "Update violation behavior"
      : "Create violation behavior";
    editorForm.elements.behaviorCode.value = behavior?.behaviorCode ?? "";
    editorForm.elements.behaviorName.value = behavior?.behaviorName ?? "";
    editorForm.elements.description.value = behavior?.description ?? "";
    editorForm.elements.severity.value = behavior?.severity ?? "medium";
    editorForm.elements.isActive.checked = behavior?.isActive ?? true;
    editor.querySelector("[data-editor-error]").textContent = "";
    editor.showModal();
    editorForm.elements.behaviorCode.focus();
  }

  function closeEditor() {
    if (!submitButton.disabled) editor.close();
  }

  function editorPayload() {
    return {
      behaviorCode: editorForm.elements.behaviorCode.value,
      behaviorName: editorForm.elements.behaviorName.value,
      description: editorForm.elements.description.value,
      severity: editorForm.elements.severity.value,
      isActive: editorForm.elements.isActive.checked,
    };
  }

  async function saveBehavior(event) {
    event.preventDefault();
    if (submitButton.disabled || !editorForm.reportValidity()) return;
    const errorElement = editor.querySelector("[data-editor-error]");
    submitButton.disabled = true;
    errorElement.textContent = "";
    try {
      if (editingId) {
        await violationBehaviorService.update(editingId, editorPayload());
      } else {
        await violationBehaviorService.create(editorPayload());
        currentPage = 1;
      }
      const successMessage = editingId
        ? "Violation behavior updated successfully."
        : "Violation behavior created successfully.";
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
      await violationBehaviorService.delete(deletingBehavior.behaviorId);
      deleteDialog.close();
      deletingBehavior = null;
      await load();
      showFeedback("Violation behavior deleted successfully.", "success");
    } catch (error) {
      errorElement.textContent = error.message || "Could not delete the violation behavior.";
      errorElement.focus();
    } finally {
      deleteButton.disabled = false;
    }
  }

  root.querySelector("[data-create]").addEventListener("click", () => openEditor());
  root.querySelector("[data-retry]").addEventListener("click", load);
  root.querySelector("[data-editor-cancel]").addEventListener("click", closeEditor);
  root.querySelector("[data-delete-cancel]").addEventListener("click", () => deleteDialog.close());
  deleteButton.addEventListener("click", confirmDelete);
  editorForm.addEventListener("submit", saveBehavior);
  filterForm.addEventListener("submit", (event) => {
    event.preventDefault();
    currentPage = 1;
    void load();
  });
  root.querySelector("[data-filter-reset]").addEventListener("click", () => {
    filterForm.reset();
    currentPage = 1;
    void load();
  });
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

  void load();
}
