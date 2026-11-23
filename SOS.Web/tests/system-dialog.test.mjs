import { test } from 'vitest';
import assert from 'node:assert/strict';
import { JSDOM } from 'jsdom';
import { createSystemDialog, showToast } from '../js/components/systemDialog.js';

test('system dialog renders untrusted content as text with accessible actions', () => {
  const dom = new JSDOM('<!doctype html><body></body>');
  const payload = '<img src=x onerror=alert(1)>';
  const dialog = createSystemDialog({
    title: 'Delete notification?',
    message: payload,
    detail: 'This action cannot be undone.',
    confirmLabel: 'Delete notification',
    tone: 'danger',
  }, dom.window.document);

  assert.equal(dialog.querySelector('.system-dialog__message').textContent, payload);
  assert.equal(dialog.querySelector('img'), null);
  assert.equal(dialog.getAttribute('aria-labelledby'), dialog.querySelector('h2').id);
  assert.equal(dialog.querySelector('.system-dialog__button--primary').textContent, 'Delete notification');
  assert.equal(dialog.querySelector('.system-dialog__button--secondary').textContent, 'Cancel');
});

test('success toast is non-blocking, dismissible, and renders messages safely', () => {
  const dom = new JSDOM('<!doctype html><body><button id="active">Active</button></body>', { pretendToBeVisual: true });
  const document = dom.window.document;
  const active = document.getElementById('active');
  active.focus();
  const payload = '<img src=x onerror=alert(1)>';

  const result = showToast({
    title: 'Notification deleted',
    message: payload,
    duration: 0,
  }, document);

  assert.ok(result);
  assert.equal(result.element.querySelector('.system-toast__message').textContent, payload);
  assert.equal(result.element.querySelector('img'), null);
  assert.equal(result.element.getAttribute('role'), 'status');
  assert.equal(document.activeElement, active);
  assert.equal(document.querySelector('.system-toast-region').getAttribute('aria-live'), 'polite');
  result.element.querySelector('.system-toast__close').click();
  assert.ok(result.element.classList.contains('is-leaving'));
});
