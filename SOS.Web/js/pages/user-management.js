import { accountService } from '../services/accountService.js';

const userTabs = document.getElementById('userTabs');
const accountTableBody = document.getElementById('accountTableBody');
const searchInput = document.getElementById('searchAccount');
const roleFilter = document.getElementById('roleFilter');
const statusFilter = document.getElementById('statusFilter');
const ekycFilter = document.getElementById('ekycFilter');
const btnFilterSearch = document.getElementById('btnFilterSearch');

let currentTab = 'user'; // 'user' or 'staff'

  // Load Accounts
  async function loadAccounts() {
    console.log("Loading accounts for tab:", currentTab);
    try {
      accountTableBody.innerHTML = '<tr><td colspan="6" style="text-align: center;">Loading...</td></tr>';
      
      const filters = {
        role: roleFilter.value,
        status: statusFilter.value,
        search: searchInput.value
      };
      
      if (currentTab === 'user' && ekycFilter.value !== '') {
        filters.ekyc = ekycFilter.value;
      }

      const response = await accountService.fetchAccounts(currentTab, filters);
      // OData might return the array directly, or inside 'value', or 'data' if wrapped
      const accounts = Array.isArray(response) ? response : (response.value || response.data || []);
      renderTable(accounts);
    } catch (error) {
      console.error(error);
      accountTableBody.innerHTML = '<tr><td colspan="6" style="text-align: center; color: red;">Failed to load data.</td></tr>';
    }
  }

  function renderTable(accounts) {
    if (accounts.length === 0) {
      accountTableBody.innerHTML = '<tr><td colspan="6" style="text-align: center;">No accounts found.</td></tr>';
      return;
    }

    accountTableBody.innerHTML = accounts.map(acc => `
      <tr>
        <td>${acc.code || acc.id}</td>
        <td>${acc.fullName}</td>
        <td>${acc.email}</td>
        <td>${acc.role}</td>
        <td><span class="status-badge status-${acc.status.toLowerCase()}">${acc.status}</span></td>
        ${currentTab === 'user' ? `<td><span class="status-badge status-${acc.hasEkyc ? 'active' : 'pending'}">${acc.hasEkyc ? 'Confirmed' : 'Unconfirmed'}</span></td>` : ''}
        <td class="table-actions">
          <button class="btn-icon" title="View Details" onclick="sessionStorage.setItem('viewAccountId', '${acc.code}'); sessionStorage.setItem('viewAccountType', '${currentTab}'); window.location.href='user-detail.html?id=${acc.code}&type=${currentTab}';">👁️</button>
          ${acc.status.toLowerCase() === 'deleted' 
            ? `<button class="btn-icon" title="Restore" onclick="window.restoreAccount('${acc.code}', '${currentTab}')">🔙</button>`
            : `<button class="btn-icon" title="Delete" onclick="window.deleteAccount('${acc.code}', '${currentTab}')">🗑️</button>`
          }
        </td>
      </tr>
    `).join('');
  }

  // Update Filters based on tab
  function updateFiltersForTab() {
    if (currentTab === 'user') {
      roleFilter.innerHTML = `
        <option value="">All Roles</option>
        <option value="Customer">Customer</option>
        <option value="Supporter">Supporter</option>
      `;
      ekycFilter.style.display = 'inline-block';
      const thEkyc = document.getElementById('thEkyc');
      if (thEkyc) thEkyc.style.display = 'table-cell';
    } else {
      roleFilter.innerHTML = `
        <option value="">All Roles</option>
        <option value="Administrator">Administrator</option>
        <option value="MapModerator">Map Moderator</option>
        <option value="Dispatcher">Dispatcher</option>
      `;
      ekycFilter.style.display = 'none';
      ekycFilter.value = '';
      const thEkyc = document.getElementById('thEkyc');
      if (thEkyc) thEkyc.style.display = 'none';
    }
  }

  // Tab Switching
  userTabs.addEventListener('click', (e) => {
    const btn = e.target.closest('.user-management-tab');
    if (btn) {
      document.querySelectorAll('.user-management-tab').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      currentTab = btn.dataset.tab;
      
      // Reset filters
      searchInput.value = '';
      statusFilter.value = '';
      updateFiltersForTab();
      
      loadAccounts();
    }
  });

  // Remove auto-search bindings
  // Filter Listeners
  btnFilterSearch.addEventListener('click', loadAccounts);
  searchInput.addEventListener('keypress', (e) => {
    if (e.key === 'Enter') {
      loadAccounts();
    }
  });

  const btnCreateAccount = document.getElementById('btnCreateAccount');
  if (btnCreateAccount) {
    btnCreateAccount.addEventListener('click', () => {
      window.location.href = `user-create.html?type=${currentTab}`;
    });
  }

// Delete Account Function
window.deleteAccount = async (code, type) => {
  if (!confirm(`Are you sure you want to delete this ${type}?`)) return;

  try {
    const response = await accountService.updateAccountStatus(code, type, 'deleted');
    if (response) {
      alert('Account deleted successfully.');
      loadAccounts();
    } else {
      alert('Failed to delete account.');
    }
  } catch (error) {
    console.error(error);
    alert('An error occurred while deleting the account.');
  }
};

// Restore Account Function
window.restoreAccount = async (code, type) => {
  if (!confirm(`Are you sure you want to restore this ${type}?`)) return;

  try {
    const response = await accountService.updateAccountStatus(code, type, 'active');
    if (response) {
      alert('Account restored successfully.');
      loadAccounts();
    } else {
      alert('Failed to restore account.');
    }
  } catch (error) {
    console.error(error);
    alert('An error occurred while restoring the account.');
  }
};

// Initial Load
updateFiltersForTab();
loadAccounts();
