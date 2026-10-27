import test from 'node:test';
import assert from 'node:assert/strict';
globalThis.window = { localStorage: { getItem: () => null, setItem() {}, removeItem() {} } };
const { authService } = await import('../js/services/authService.js');
const { mountChangePassword } = await import('../js/pages/auth/changePassword.js');
const { mountProfilePasswordStatus } = await import('../js/pages/profilePasswordStatus.js');

test('password form requires current password only when the API reports one', async () => {
  for (const hasPassword of [false, true]) {
    const group = {};
    const fields = {
      '#oldPassword': { value: 'current', closest: () => group },
      '#newPassword': { value: 'StrongPass1!' },
      '#confirmPassword': { value: 'StrongPass1!' },
      'button[type="submit"]': {},
    };
    let submit;
    let payload;
    const feedback = {};
    globalThis.document = { getElementById: id => id === 'passwordFeedback' ? feedback : { addEventListener() {} } };
    window.alert = () => {};
    window.location = { assign() {} };
    authService.getPasswordStatus = async () => ({ hasPassword, isGoogleLinked: true });
    authService.changePassword = async value => { payload = value; };
    await mountChangePassword({ querySelector: selector => fields[selector], addEventListener: (_, handler) => { submit = handler; } });
    assert.equal(group.hidden, !hasPassword);
    assert.equal(fields['#oldPassword'].required, hasPassword);
    await submit({ preventDefault() {} });
    assert.equal(payload.oldPassword, hasPassword ? 'current' : '');
    assert.equal(payload.confirmPassword, 'StrongPass1!');
  }
});

test('unknown password status blocks submission and offers retry', async () => {
  const button = {};
  const retry = { addEventListener() {} };
  globalThis.document = { getElementById: id => id === 'retryPasswordStatus' ? retry : {} };
  authService.getPasswordStatus = async () => { throw new Error('Network unavailable'); };
  await mountChangePassword({ querySelector: selector => selector.startsWith('button') ? button : { closest: () => ({}) }, addEventListener() {} });
  assert.equal(button.disabled, true);
  assert.equal(retry.hidden, false);
});

test('profile warning is visible only for Google accounts without passwords', async () => {
  for (const hasPassword of [false, true]) {
    const notice = {};
    globalThis.document = { getElementById: id => id === 'passwordSetupNotice' ? notice : {} };
    authService.getPasswordStatus = async () => ({ hasPassword, isGoogleLinked: true });
    await mountProfilePasswordStatus();
    assert.equal(notice.hidden, hasPassword);
  }
});
