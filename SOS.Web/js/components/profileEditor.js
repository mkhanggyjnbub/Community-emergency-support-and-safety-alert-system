export function fitProfileEditor(modal) {
  const navbar = document.querySelector('.navbar') || document.querySelector('[data-component="navbar"]');
  const bottom = Math.max(0, Math.min(navbar?.getBoundingClientRect().bottom || 0, window.innerHeight - 160));
  modal.style.setProperty('--profile-nav-bottom', `${bottom}px`);
}

export function validateProfileEditor(modal) {
  const fields = [
    ['modalFirstName', 'Enter your first name.'],
    ['modalLastName', 'Enter your last name.'],
    ['modalContactPhone', 'Enter your phone number.'],
    ['modalGender', 'Select your gender.'],
    ['modalDob', 'Select your date of birth.'],
  ];
  for (const [id, message] of fields) {
    const input = modal.querySelector(`#${id}`);
    if (!input || input.closest('[style*="display: none"]')) continue;
    input.required = true;
    input.setCustomValidity(input.value.trim() ? '' : message);
    if (id === 'modalContactPhone' && input.value.trim() && !/^\+?[0-9][0-9 ]{7,18}[0-9]$/.test(input.value.trim())) {
      input.setCustomValidity('Enter a valid phone number.');
    }
    const now = new Date();
    const today = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    if (id === 'modalDob' && input.value > today) {
      input.setCustomValidity('Date of birth cannot be in the future.');
    }
    if (!input.reportValidity()) { input.focus(); return false; }
  }
  return true;
}
