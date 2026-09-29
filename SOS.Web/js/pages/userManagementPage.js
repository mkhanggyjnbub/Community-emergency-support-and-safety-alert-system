import { createPagination } from "../components/pagination.js";
import { renderTable } from "../components/table.js";
import { userService } from "../services/userService.js";
import {
  createStatusEditor,
  matchesSearch,
  renderBadge,
  renderDate,
  setFeedback,
} from "./accountManagementHelpers.js";

const PAGE_SIZE = 10;

export function mountUserManagementPage(root) {
  const tableContainer = root.querySelector("[data-user-table]");
  const paginationContainer = root.querySelector("[data-pagination]");
  const feedback = root.querySelector("[data-feedback]");
  const loading = root.querySelector("[data-loading]");
  const searchInput = root.querySelector('[name="search"]');
  const typeFilter = root.querySelector('[name="userType"]');
  const statusFilter = root.querySelector('[name="status"]');
  const refreshButton = root.querySelector("[data-refresh]");
  let users = [];
  let page = 1;

  function filteredUsers() {
    const search = searchInput.value.trim();
    return users.filter((user) => (
      matchesSearch(user, search, ["fullName", "email", "phoneNumber", "connectionCode"])
      && (!typeFilter.value || user.userType === typeFilter.value)
      && (!statusFilter.value || user.status.toLowerCase() === statusFilter.value)
    ));
  }

  function render() {
    const filtered = filteredUsers();
    const totalPages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE));
    page = Math.min(page, totalPages);
    const visible = filtered.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);
    renderTable(tableContainer, {
      rows: visible,
      columns: [
        { key: "fullName", label: "Name" },
        { key: "email", label: "Email" },
        { key: "userType", label: "Type", render: (user, cell) => renderBadge(user.userType, cell) },
        { key: "credibilityScore", label: "Credibility" },
        { key: "status", label: "Status", render: (user, cell) => renderBadge(user.status, cell) },
        { key: "createdAt", label: "Created", render: (user, cell) => renderDate(user.createdAt, cell) },
        {
          key: "actions",
          label: "Change status",
          render: (user, cell) => cell.append(createStatusEditor(user.status, async (status) => {
            try {
              const updated = await userService.updateStatus(user.userId, status);
              users = users.map((item) => item.userId === updated.userId ? updated : item);
              setFeedback(feedback, `Updated ${updated.fullName} to ${updated.status}.`);
              render();
            } catch (error) {
              setFeedback(feedback, error.message, true);
            }
          })),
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
      users = await userService.listUsers();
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

  [searchInput, typeFilter, statusFilter].forEach((control) => {
    control.addEventListener("input", () => {
      page = 1;
      render();
    });
  });
  refreshButton.addEventListener("click", load);
  load();
}
