import { test } from 'vitest';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { JSDOM } from 'jsdom';
import {
  createManagedNotificationDialog,
  shouldShowManagedNotificationPopup,
} from '../js/components/managedNotificationPopup.js';

const notification = {
  notificationId: 'notification-1',
  notificationType: 'normal',
  title: 'Planned maintenance',
  summary: 'The service will be briefly unavailable.',
  senderName: 'Admin',
  senderRole: 'Administrator',
  createdAt: '2026-11-03T05:30:00Z',
};

test('managed popup accepts emergency and SOS lifecycle notifications for app users', () => {
  assert.equal(shouldShowManagedNotificationPopup(notification, 'Customer'), false);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'emergency' }, 'Supporter'), true);
  const currentSos = { ...notification, notificationType: 'sos_alert', createdAt: new Date().toISOString() };
  assert.equal(shouldShowManagedNotificationPopup(currentSos, 'Supporter'), true);
  assert.equal(shouldShowManagedNotificationPopup(currentSos, 'Customer'), false);
  assert.equal(shouldShowManagedNotificationPopup({ ...currentSos, createdAt: '2026-11-05T04:06:00Z' }, 'Supporter'), false);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'rescue_accepted' }, 'Customer'), true);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'rescue_cancelled' }, 'Customer'), true);
  const reinforcement = { ...notification, notificationType: 'additional_rescue_support', createdAt: new Date().toISOString() };
  assert.equal(shouldShowManagedNotificationPopup(reinforcement, 'Supporter'), true);
  assert.equal(shouldShowManagedNotificationPopup({ ...reinforcement, createdAt: '2026-11-05T04:06:00Z' }, 'Supporter'), false);
  assert.equal(shouldShowManagedNotificationPopup(reinforcement, 'Customer'), false);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'additional_rescue_accepted' }, 'Supporter'), true);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'sos_cancelled' }, 'Supporter'), true);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'sos_safe' }, 'Supporter'), true);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'supporter_lifecycle_changed' }, 'Customer'), true);
  const accessChanged = { ...notification, notificationType: 'credibility_access_changed' };
  assert.equal(shouldShowManagedNotificationPopup(accessChanged, 'Customer'), true);
  assert.equal(shouldShowManagedNotificationPopup(accessChanged, 'Supporter'), true);
  assert.equal(shouldShowManagedNotificationPopup(accessChanged, 'Dispatcher'), true);
  assert.equal(shouldShowManagedNotificationPopup(accessChanged, 'Administrator'), false);
  assert.equal(shouldShowManagedNotificationPopup({ ...notification, notificationType: 'safety_circle_request' }, 'Customer'), false);
  assert.equal(shouldShowManagedNotificationPopup(notification, 'Administrator'), false);
  assert.equal(shouldShowManagedNotificationPopup(notification, 'Customer', true), false);
});

test('emergency popup renders notification content as text', () => {
  const dom = new JSDOM('<!doctype html><body></body>');
  const emergency = { ...notification, notificationType: 'emergency' };
  const dialog = createManagedNotificationDialog(emergency, dom.window.document);
  assert.match(dialog.className, /managed-notification-popup--emergency/);
  assert.equal(dialog.querySelector('.managed-notification-popup__badge').textContent, 'EMERGENCY ALERT');
  assert.equal(dialog.querySelector('h2').textContent, notification.title);
  assert.equal(dialog.querySelector('.managed-notification-popup__content').textContent, notification.summary);
});

test('acknowledging an emergency popup persists the read state before closing', async () => {
  const dom = new JSDOM('<!doctype html><body></body>');
  const emergency = { ...notification, notificationType: 'emergency' };
  let acknowledged = false;
  let closed = false;
  const dialog = createManagedNotificationDialog(
    emergency,
    dom.window.document,
    async () => { acknowledged = true; },
  );
  dialog.close = () => { closed = true; };

  dialog.querySelector('button').click();
  await new Promise((resolve) => setTimeout(resolve, 0));

  assert.equal(acknowledged, true);
  assert.equal(closed, true);
});

test('home page starts the application notification runtime after personalization', async () => {
  const source = await readFile(new URL('../js/pages/homePage.js', import.meta.url), 'utf8');
  assert.match(source, /personalizeHome\(\)\.finally\(\(\) => import\("\.\.\/app\.js"\)\)/);
});
