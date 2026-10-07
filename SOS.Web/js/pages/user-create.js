import { accountService } from '../../js/services/accountService.js';

const tabButtons = document.querySelectorAll('.user-management-tab');
const accountTypeInput = document.getElementById('accountType');
  const roleSelect = document.getElementById('role');
  const form = document.getElementById('createAccountForm');
  const btnSubmit = document.getElementById('btnSubmit');
  const createError = document.getElementById('createError');

  // Pre-fill type from URL if specified (e.g. from user-management tab)
  const urlParams = new URLSearchParams(window.location.search);
  const typeParam = urlParams.get('type');
  if (typeParam && (typeParam === 'user' || typeParam === 'staff')) {
    accountTypeInput.value = typeParam;
    tabButtons.forEach(btn => {
      if (btn.dataset.tab === typeParam) {
        btn.classList.add('active');
      } else {
        btn.classList.remove('active');
      }
    });
  }

  // Handle Role dropdown population based on selected type
  function updateRoleOptions() {
    const selectedType = accountTypeInput.value;
    roleSelect.innerHTML = ''; // clear

    if (selectedType === 'user') {
      const roles = ['Customer', 'Supporter'];
      roles.forEach(r => {
        const option = document.createElement('option');
        option.value = r;
        option.textContent = r;
        roleSelect.appendChild(option);
      });
    } else {
      const positions = ['Administrator', 'Dispatcher', 'MapModerator'];
      positions.forEach(p => {
        const option = document.createElement('option');
        option.value = p;
        option.textContent = p;
        roleSelect.appendChild(option);
      });
    }
  }

  // Bind click event to tabs
  tabButtons.forEach(btn => {
    btn.addEventListener('click', (e) => {
      tabButtons.forEach(b => b.classList.remove('active'));
      const clickedBtn = e.target;
      clickedBtn.classList.add('active');
      accountTypeInput.value = clickedBtn.dataset.tab;
      updateRoleOptions();
    });
  });

  // Initial population
  updateRoleOptions();

  // Handle form submission
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    createError.style.display = 'none';
    btnSubmit.disabled = true;
    btnSubmit.textContent = 'Creating...';

    const accountType = accountTypeInput.value;
    const fullName = document.getElementById('fullName').value.trim();
    const role = document.getElementById('role').value;
    const email = document.getElementById('email').value.trim();
    const phoneNumber = document.getElementById('phoneNumber').value.trim();
    const password = document.getElementById('password').value;

    const data = {
      accountType,
      fullName,
      role,
      email,
      phoneNumber,
      password
    };

    try {
      const newAccount = await accountService.createAccount(data);
      if (newAccount) {
        alert('Account created successfully!');
        window.location.href = `user-management.html?tab=${accountType}`;
      }
    } catch (error) {
      createError.textContent = error.message || 'Failed to create account.';
      createError.style.display = 'block';
    } finally {
      btnSubmit.disabled = false;
      btnSubmit.textContent = 'Create Account';
    }
  });
