import { test } from 'vitest';
import assert from 'node:assert/strict';

globalThis.window = { location: { hostname: 'localhost' }, addEventListener() {} };
const { mountGoogleLogin } = await import('../js/pages/auth/googleLogin.js');
const { authService } = await import('../js/services/authService.js');

test('User and Staff Google buttons render without machine-local configuration', async () => {
  delete globalThis.APP_CONFIG;
  const clients = [];
  let renders = 0;
  globalThis.google = { accounts: { id: {
    initialize(config) { clients.push(config.client_id); },
    renderButton() { renders++; },
  } } };
  try {
    for (const type of ['USER', 'STAFF']) {
      const feedback = { hidden: true, textContent: '' };
      await mountGoogleLogin({ clientWidth: 280, replaceChildren() {} }, feedback, type);
      assert.equal(feedback.hidden, true);
    }
    assert.equal(renders, 2);
    assert.deepEqual(clients, Array(2).fill('298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com'));
  } finally {
    delete globalThis.google;
  }
});

test('Google button uses generic text, fits its container and keeps the staff login flow', async () => {
  globalThis.APP_CONFIG = { googleClientId: 'test-client-id' };
  const renders = [];
  let initialized, resize, redirected, calls = 0;
  globalThis.ResizeObserver = class {
    constructor(callback) { resize = callback; }
    observe() {}
    disconnect() {}
  };
  globalThis.google = { accounts: { id: {
    initialize(config) { initialized = config; },
    renderButton(container, config) { renders.push(config); container.children.push('google-button'); },
  } } };
  globalThis.document = { getElementById: () => ({ value: 'existing-app-password' }) };
  window.location.assign = url => { redirected = url; };
  const container = { clientWidth: 280, children: [], replaceChildren() { this.children = []; } };
  const feedback = { hidden: true, textContent: '' };
  const original = authService.googleLogin;
  try {
    authService.googleLogin = async (credential, password, type) => {
      calls++;
      assert.equal(credential, 'google-credential');
      assert.equal(password, 'existing-app-password');
      assert.equal(type, 'STAFF');
      return { role: 'Dispatcher', loginType: 'STAFF' };
    };
    await mountGoogleLogin(container, feedback, 'STAFF');
    assert.equal(initialized.auto_select, false);
    assert.deepEqual(renders[0], { type: 'standard', theme: 'outline', size: 'medium', text: 'signin_with', locale: 'en', width: 280 });
    container.clientWidth = 220;
    resize();
    assert.equal(renders.at(-1).width, 220);
    assert.equal(container.children.length, 1);
    await Promise.all([initialized.callback({ credential: 'google-credential' }), initialized.callback({ credential: 'google-credential' })]);
    assert.equal(calls, 1);
    assert.match(redirected, /pages\/dashboard\/dashboard.html$/);
    assert.equal(container.inert, false);
    assert.equal(feedback.hidden, true);
  } finally {
    authService.googleLogin = original;
    delete globalThis.ResizeObserver;
    delete globalThis.google;
    delete globalThis.document;
    delete globalThis.APP_CONFIG;
  }
});
