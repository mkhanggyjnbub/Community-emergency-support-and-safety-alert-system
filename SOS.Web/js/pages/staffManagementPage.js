import { createPagination } from "../components/pagination.js";
import { renderTable } from "../components/table.js";
import { staffService } from "../services/staffService.js";
import {
  createStatusEditor,
  matchesSearch,
  renderBadge,
  renderDate,
  setFeedback,
} from "./accountManagementHelpers.js";

const PAGE_SIZE = 10;

function requestFromForm(form, includePassword = false) {
  const data = new FormData(form);
  const request = {
    position: String(data.get("position") ?? ""),
    assignedArea: String(data.get("assignedArea") ?? "").trim() || null,
    email: String(data.get("email") ?? "").trim(),
    phoneNumber: String(data.get("phoneNumber") ?? "").trim() || null,
    fullName: String(data.get("fullName") ?? "").trim(),
  };
  if (includePassword) {
    request.staffCode = String(data.get("staffCode") ?? "").trim();
    request.temporaryPassword = String(data.get("temporaryPassword") ?? "");
  }
  return request;
}

function closeDialogOnCancel(dialog) {
  dialog.querySelector("[data-cancel]").addEventListener("click", () => dialog.close());
}

export function mountStaffManagementPage(root) {
  const tableContainer = root.querySelector("[data-staff-table]");
  const paginationContainer = root.querySelector("[data-pagination]");
  const feedback = root.querySelector("[data-feedback]");
  const loading = root.querySelector("[data-loading]");
  const searchInput = root.querySelector('[name="search"]');
  const positionFilter = root.querySelector('[name="positionFilter"]');
  const statusFilter = root.querySelector('[name="statusFilter"]');
  const refreshButton = root.querySelector("[data-refresh]");
  const createButton = root.querySelector("[data-create-staff]");
  const createDialog = root.querySelector("[data-create-dialog]");
  const createForm = createDialog.querySelector("form");
  const createFeedback = createDialog.querySelector("[data-dialog-feedback]");
  const editDialog = root.querySelector("[data-edit-dialog]");
  const editForm = editDialog.querySelector("form");
  const editFeedback = editDialog.querySelector("[data-dialog-feedback]");
  let staffMembers = [];
  let page = 1;

  function filteredStaff() {
    const search = searchInput.value.trim();
    return staffMembers.filter((staff) => (
      matchesSearch(staff, search, ["fullName", "email", "phoneNumber", "staffCode", "assignedArea"])
      && (!positionFilter.value || staff.position === positionFilter.value)
      && (!statusFilter.value || staff.status.toLowerCase() === statusFilter.value)
    ));
  }

  function openEditDialog(staff) {
    editForm.dataset.staffId = staff.staffId;
    editForm.elements.fullName.value = staff.fullName;
    editForm.elements.email.value = staff.email;
    editForm.elements.phoneNumber.value = staff.phoneNumber ?? "";
    editForm.elements.position.value = staff.position;
    editForm.elements.assignedArea.value = staff.assignedArea ?? "";
    setFeedback(editFeedback, "");
    editDialog.showModal();
  }

  function render() {
    const filtered = filteredStaff();
    const totalPages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE));
    page = Math.min(page, totalPages);
    const visible = filtered.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);
    renderTable(tableContainer, {
      rows: visible,
      columns: [
        { key: "staffCode", label: "Staff code" },
        { key: "fullName", label: "Name" },
        { key: "email", label: "Email" },
        { key: "position", label: "Position", render: (staff, cell) => renderBadge(staff.position, cell) },
        { key: "assignedArea", label: "Assigned area" },
        { key: "status", label: "Status", render: (staff, cell) => renderBadge(staff.status, cell) },
        { key: "createdAt", label: "Created", render: (staff, cell) => renderDate(staff.createdAt, cell) },
        {
          key: "actions",
          label: "Actions",
          render: (staff, cell) => {
            const actions = document.createElement("div");
            actions.className = "stacked-actions";
            const editButton = document.createElement("button");
            editButton.type = "button";
            editButton.className = "button button--secondary button--small";
            editButton.textContent = "Edit";
            editButton.addEventListener("click", () => openEditDialog(staff));
            actions.append(editButton, createStatusEditor(staff.status, async (status) => {
              try {
                const updated = await staffService.updateStatus(staff.staffId, status);
                staffMembers = staffMembers.map((item) => item.staffId === updated.staffId ? updated : item);
                setFeedback(feedback, `Updated ${updated.fullName} to ${updated.status}.`);
                render();
              } catch (error) {
                setFeedback(feedback, error.message, true);
              }
            }));
            cell.append(actions);
          },
        },
      ],
    });
    paginationContainer.replaceChildren(createPagination({
      page,
      totalPages,
      onPageChange: (nextPage) => {
        page = nextPage;
        render();
      },
    }));
  }

  async function load() {
    loading.hidden = false;
    tableContainer.setAttribute("aria-busy", "true");
    setFeedback(feedback, "");
    refreshButton.disabled = true;
    try {
      staffMembers = await staffService.listStaff();
      render();
    } catch (error) {
      tableContainer.replaceChildren();
      paginationContainer.replaceChildren();
      setFeedback(feedback, error.message, true);
    } finally {
      loading.hidden = true;
      tableContainer.removeAttribute("aria-busy");
      refreshButton.disabled = false;
    }
  }

  createButton.addEventListener("click", () => {
    createForm.reset();
    setFeedback(createFeedback, "");
    createDialog.showModal();
  });
  closeDialogOnCancel(createDialog);
  closeDialogOnCancel(editDialog);

  createForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const submitButton = createForm.querySelector('button[type="submit"]');
    submitButton.disabled = true;
    setFeedback(createFeedback, "");
    try {
      const created = await staffService.createStaff(requestFromForm(createForm, true));
      staffMembers = [created, ...staffMembers];
      createDialog.close();
      setFeedback(feedback, `Created staff account ${created.staffCode}.`);
      render();
    } catch (error) {
      setFeedback(createFeedback, error.message, true);
    } finally {
      submitButton.disabled = false;
    }
  });

  editForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const submitButton = editForm.querySelector('button[type="submit"]');
    submitButton.disabled = true;
    setFeedback(editFeedback, "");
    try {
      const updated = await staffService.updateStaff(
        editForm.dataset.staffId,
        requestFromForm(editForm),
      );
      staffMembers = staffMembers.map((item) => item.staffId === updated.staffId ? updated : item);
      editDialog.close();
      setFeedback(feedback, `Updated ${updated.fullName}.`);
      render();
    } catch (error) {
      setFeedback(editFeedback, error.message, true);
    } finally {
      submitButton.disabled = false;
    }
  });

  [searchInput, positionFilter, statusFilter].forEach((control) => {
    control.addEventListener("input", () => {
      page = 1;
      render();
    });
  });
  refreshButton.addEventListener("click", load);
  load();
}
