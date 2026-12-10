import { profileService } from '../services/profileService.js';
import { qrcode } from '../vendor/qrcode.mjs';

const copyIconPath = 'M8 8V5a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-3M5 8h9a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-9a2 2 0 0 1 2-2Z';
const checkIconPath = 'M5 12l4 4L19 6';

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

function manualConnectionCode(connectionCode, feedback) {
  const code = element('p', 'personal-qr-dialog__code', connectionCode.slice(0, -1));
  const end = element('span', 'personal-qr-dialog__code-end', connectionCode.slice(-1));
  const copy = element('button', 'personal-qr-dialog__copy');
  copy.type = 'button';
  copy.setAttribute('aria-label', 'Copy connection code');

  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  const path = document.createElementNS(svg.namespaceURI, 'path');
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('aria-hidden', 'true');
  path.setAttribute('d', copyIconPath);
  svg.append(path);
  copy.append(svg);
  end.append(copy);
  code.append(end);

  copy.addEventListener('click', async () => {
    feedback.textContent = '';
    try {
      await navigator.clipboard.writeText(connectionCode);
      path.setAttribute('d', checkIconPath);
      feedback.classList.remove('is-error');
      feedback.textContent = 'Connection code copied.';
    } catch {
      path.setAttribute('d', copyIconPath);
      feedback.classList.add('is-error');
      feedback.textContent = 'Could not copy. Select the connection code to copy it manually.';
    }
  });
  return code;
}

export function openPersonalQr(trigger, initialProfile) {
  const dialog = element('dialog', 'personal-qr-dialog');
  dialog.setAttribute('aria-label', 'Personal QR Code');
  const close = element('button', 'personal-qr-dialog__close', '×');
  close.type = 'button'; close.setAttribute('aria-label', 'Close QR code');
  close.addEventListener('click', () => dialog.close());
  const content = element('div', 'personal-qr-dialog__content');
  content.setAttribute('aria-live', 'polite');
  const feedback = element('div', 'personal-qr-dialog__feedback');
  feedback.setAttribute('role', 'status');
  dialog.append(close, element('h2', '', 'Personal QR Code'), element('p', '', 'Show this to connect instantly.'), content, feedback);
  const closeOnLogout = () => dialog.close();
  document.addEventListener('sos:logout', closeOnLogout);
  dialog.addEventListener('close', () => {
    document.removeEventListener('sos:logout', closeOnLogout);
    dialog.remove();
    if (trigger?.isConnected) trigger.focus();
  }, { once: true });
  document.body.append(dialog);
  dialog.showModal();
  async function load(loadedProfile) {
    content.textContent = 'Loading QR code…';
    try {
      const profile = loadedProfile ?? await profileService.getProfile();
      if (!dialog.isConnected) return;
      const dataUrl = personalQrDataUrl(profile.connectionCode);
      const image = element('img', 'personal-qr-dialog__image');
      image.src = dataUrl; image.alt = 'Personal connection QR code';
      image.width = 220; image.height = 220;
      content.replaceChildren(element('p', 'personal-qr-dialog__name', profile.fullName), image,
        element('p', 'personal-qr-dialog__label', 'Manual Connection Code'), manualConnectionCode(profile.connectionCode, feedback));
    } catch (error) {
      if (!dialog.isConnected) return;
      content.textContent = error.status === 401 ? 'Please sign in again to view your QR code.' : 'Could not load your personal QR code.';
      const retry = element('button', 'btn-outline', 'Retry');
      retry.type = 'button';
      retry.addEventListener('click', () => load());
      content.append(retry);
    }
  }
  void load(initialProfile);
  return dialog;
}
