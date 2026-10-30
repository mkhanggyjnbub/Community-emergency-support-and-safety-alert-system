import { afterEach, beforeEach, test, vi } from 'vitest';
import assert from 'node:assert/strict';
import { JSDOM } from 'jsdom';

globalThis.window = { location: new URL('http://localhost:3000/'), addEventListener() {} };
globalThis.document = { getElementById() { return null; }, querySelectorAll() { return []; } };
const { authService } = await import('../js/services/authService.js');
const { mountRegister } = await import('../js/pages/auth/register.js');
let dom, form, button, feedback, register;

beforeEach(() => {
  vi.useFakeTimers();
  dom = new JSDOM(`<form>
    <input name="fullName" value="New User"><input name="phone" value="0918765432">
    <input name="email" value="new@example.test"><input name="password" value="Str0ng!Pass">
    <input name="confirmPassword" value="Str0ng!Pass">
    <button type="submit">Create Account <span>→</span></button>
    <p data-form-error hidden tabindex="-1"></p>
    </form><div id="rule-length" class="rule invalid">Min. 8 characters</div>
    <div id="rule-case" class="rule invalid">Upper & lower case</div>
    <div id="rule-number" class="rule invalid">At least 1 number</div>
    <div id="rule-special" class="rule invalid">Special symbol</div>`, { url: 'http://localhost:3000/' });
  globalThis.window = dom.window;
  globalThis.document = dom.window.document;
  globalThis.sessionStorage = dom.window.sessionStorage;
  form = document.querySelector('form'); button = form.querySelector('button');
  feedback = form.querySelector('[data-form-error]');
  register = vi.spyOn(authService, 'register');
});
afterEach(() => {
  window.dispatchEvent(new window.Event('pagehide'));
  dom.window.close(); vi.restoreAllMocks(); vi.clearAllTimers(); vi.useRealTimers();
  delete globalThis.window; delete globalThis.document; delete globalThis.sessionStorage;
});
async function submit() {
  form.dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true }));
  await Promise.resolve(); await Promise.resolve();
}

test('prefilled passwords and subsequent edits update satisfied conditions', () => {
  mountRegister(form);
  assert.equal(document.querySelectorAll('.rule.invalid').length, 0);
  assert.match(document.getElementById('rule-length').getAttribute('aria-label'), /^Met:/);
  form.elements.password.value = 'abc';
  form.elements.password.dispatchEvent(new window.Event('input'));
  assert.equal(document.querySelectorAll('.rule.invalid').length, 4);
  assert.match(document.getElementById('rule-number').getAttribute('aria-label'), /^Not met:/);
});

test('429 honors Retry-After, blocks repeat submissions and unlocks without auto-retry', async () => {
  register.mockRejectedValue(Object.assign(new Error('Too many attempts.'), { status: 429, retryAfter: 3 }));
  mountRegister(form); await submit();
  assert.equal(button.disabled, true); assert.equal(button.textContent, 'Try again in 3s');
  assert.match(feedback.textContent, /wait 3 seconds/);
  await submit(); assert.equal(register.mock.calls.length, 1);
  vi.advanceTimersByTime(2000); assert.equal(button.textContent, 'Try again in 1s');
  vi.advanceTimersByTime(1000); assert.equal(button.disabled, false);
  assert.equal(feedback.textContent, 'You can try registering again now.');
  assert.match(button.textContent, /Create Account/); assert.equal(register.mock.calls.length, 1);
  assert.equal(sessionStorage.getItem('registration_retry_until'), null);
});

test('email delivery 503 shows its safe error and keeps registration unverified', async () => {
  register.mockRejectedValue(Object.assign(new Error("We couldn't send your verification email."), { status: 503, retryAfter: 60 }));
  mountRegister(form); await submit();
  assert.equal(feedback.hidden, false); assert.match(feedback.textContent, /verification email/);
  assert.equal(button.disabled, true); assert.equal(button.textContent, 'Try again in 60s');
  assert.equal(sessionStorage.getItem('temp_register_email'), null);
  assert.equal(sessionStorage.getItem('otp_flow'), null);
});

test('validation/conflict errors allow correction without starting a cooldown', async () => {
  register.mockRejectedValue(Object.assign(new Error('Email is already registered.'), { status: 409 }));
  mountRegister(form); await submit();
  assert.equal(feedback.textContent, 'Email is already registered.'); assert.equal(button.disabled, false);
  assert.equal(sessionStorage.getItem('registration_retry_until'), null);
});

test('saved cooldown survives reload and restarts after a pagehide/pageshow cycle', () => {
  sessionStorage.setItem('registration_retry_until', String(Date.now() + 5000));
  mountRegister(form); assert.equal(button.textContent, 'Try again in 5s');
  window.dispatchEvent(new window.Event('pagehide'));
  vi.advanceTimersByTime(2000); window.dispatchEvent(new window.Event('pageshow'));
  assert.equal(button.textContent, 'Try again in 3s');
  vi.advanceTimersByTime(3000); assert.equal(button.disabled, false);
});
