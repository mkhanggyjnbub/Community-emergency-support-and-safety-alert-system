import { profileService } from '../services/profileService.js';
import { qrcode } from '../vendor/qrcode.mjs';

function element(tag, className, text) {
  const node = document.createElement(tag);
  node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

export function personalQrDataUrl(connectionCode) {
  if (typeof connectionCode !== 'string' || !connectionCode.trim()) throw new Error('Your personal connection code is unavailable.');
  const qr = qrcode(0, 'M');
  qr.addData(connectionCode);
  qr.make();
  return qr.createDataURL(6, 24);
}

export function openPersonalQr(trigger) {
  const dialog = element('dialog', 'personal-qr-dialog');
  dialog.setAttribute('aria-label', 'Personal QR Code');
  const close = element('button', 'personal-qr-dialog__close', '×');
  close.type = 'button'; close.setAttribute('aria-label', 'Close QR code');
  close.addEventListener('click', () => dialog.close());
  const content = element('div', 'personal-qr-dialog__content');
  content.setAttribute('aria-live', 'polite');
  dialog.append(close, element('h2', '', 'Personal QR Code'), element('p', '', 'Show this to connect instantly.'), content);
  dialog.addEventListener('close', () => { dialog.remove(); if (trigger?.isConnected) trigger.focus(); }, { once: true });
  document.body.append(dialog);
  dialog.showModal();
  async function load() {
    content.textContent = 'Loading QR code…';
    try {
      const profile = await profileService.getProfile();
      if (!dialog.isConnected) return;
      const dataUrl = personalQrDataUrl(profile.connectionCode);
      const image = element('img', 'personal-qr-dialog__image');
      image.src = dataUrl; image.alt = 'Personal connection QR code';
      image.width = 220; image.height = 220;
      content.replaceChildren(element('p', 'personal-qr-dialog__name', profile.fullName), image,
        element('p', 'personal-qr-dialog__label', 'Manual Connection Code'), element('p', 'personal-qr-dialog__code', profile.connectionCode));
    } catch (error) {
      if (!dialog.isConnected) return;
      content.textContent = error.status === 401 ? 'Please sign in again to view your QR code.' : 'Could not load your personal QR code.';
      const retry = element('button', 'btn-outline', 'Retry');
      retry.type = 'button'; retry.addEventListener('click', load); content.append(retry);
    }
  }
  void load();
  return dialog;
}
