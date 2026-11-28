import { accountService } from '../services/accountService.js';
import { validator } from '../utils/validator.js';
import { accountPageLink, accountPageParameters } from '../utils/accountNavigation.js';
import { showNotice } from '../components/systemDialog.js';

const tabButtons = document.querySelectorAll('.user-management-tab');
const accountTypeInput = document.getElementById('accountType');
  const roleSelect = document.getElementById('role');
  const form = document.getElementById('createAccountForm');
  const btnSubmit = document.getElementById('btnSubmit');
  const createError = document.getElementById('createError');

  form.hidden = true;
  let canCreate = false;
  try { await accountService.requireAccess({ create: true }); canCreate = true; form.hidden = false; }
  catch (error) { createError.textContent = error.message; createError.style.display = 'block'; }

  // Pre-fill type from URL if specified (e.g. from user-management tab)
  const urlParams = accountPageParameters(window.location);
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
    const passwordInput = document.getElementById('password');
    passwordInput.minLength = selectedType === 'staff' ? 6 : 8;
    passwordInput.placeholder = 'Enter initial password';
    document.getElementById('passwordHint').textContent = selectedType === 'staff' ? 'At least 6 characters for staff accounts. Spaces are allowed.' : 'At least 8 characters with uppercase, lowercase, a number and a special character. Spaces are allowed.';
    roleSelect.replaceChildren();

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
    updatePreview();
  }

  // Bind click event to tabs
  tabButtons.forEach(btn => {
    btn.addEventListener('click', (e) => {
      tabButtons.forEach(b => b.classList.remove('active'));
      const clickedBtn = e.currentTarget;
      clickedBtn.classList.add('active');
      accountTypeInput.value = clickedBtn.dataset.tab;
      tabButtons.forEach(tab => tab.setAttribute('aria-pressed', String(tab === clickedBtn)));
      updateRoleOptions();
    });
  });

  function updatePreview() {
    const name = document.getElementById('fullName').value.trim();
    document.getElementById('previewName').textContent = name || 'New account';
    document.getElementById('previewInitials').textContent = name ? name.split(/\s+/u).slice(0, 2).map(word => [...word][0]).join('').toUpperCase() : 'NA';
    document.getElementById('previewEmail').textContent = document.getElementById('email').value.trim() || 'Not provided';
    document.getElementById('previewPhone').textContent = document.getElementById('phoneNumber').value.trim() || 'Not provided';
    document.getElementById('previewRole').textContent = roleSelect.value;
    document.getElementById('previewType').textContent = accountTypeInput.value === 'staff' ? 'Staff' : 'User';
    tabButtons.forEach(tab => tab.setAttribute('aria-pressed', String(tab.dataset.tab === accountTypeInput.value)));
  }
  form.addEventListener('input', updatePreview);
  roleSelect.addEventListener('change', updatePreview);
  document.getElementById('toggleAccountPassword').addEventListener('click', event => {
    const input = document.getElementById('password');
    const showing = input.type === 'password'; input.type = showing ? 'text' : 'password';
    event.currentTarget.textContent = showing ? 'Hide' : 'Show';
    event.currentTarget.setAttribute('aria-pressed', String(showing));
  });

  // Initial population
  updateRoleOptions();

  // Handle form submission
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!canCreate || btnSubmit.disabled) return;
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
      if (accountType === 'user' && !validator.isStrongPassword(password)) throw new Error('User password needs at least 8 characters, uppercase, lowercase, a number and a special character.');
      const newAccount = await accountService.createAccount(data);
      if (newAccount) {
        await showNotice({
          title: 'Account created',
          message: 'The account is pending verification. Ask the account owner to use Forgot Password on the matching User or Staff sign-in page to verify their email and set a password.',
          tone: 'success',
        });
        window.location.href = accountPageLink('user-management', { tab: accountType });
      }
    } catch (error) {
      createError.textContent = error.message || 'Failed to create account.';
      createError.style.display = 'block';
      createError.focus();
    } finally {
      btnSubmit.disabled = false;
      btnSubmit.textContent = 'Create Account';
    }
  });
