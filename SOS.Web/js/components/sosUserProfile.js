import { profileService } from '../services/profileService.js';
import { avatarDataUrl } from '../utils/avatar.js';

function node(tag, className, text) {
  const element = document.createElement(tag);
  element.className = className;
  if (text !== undefined) element.textContent = text;
  return element;
}

export function profileAvatar(profile) {
  const image = node('img', 'sos-user-profile__avatar');
  image.alt = profile.fullName || 'User avatar';
  let url;
  try { url = new URL(profile.avatarUrl); } catch { /* Use local initials for a missing avatar. */ }
  image.src = url && ['http:', 'https:'].includes(url.protocol) ? url.href : avatarDataUrl(profile.fullName);
  image.addEventListener('error', () => { image.src = avatarDataUrl(profile.fullName); }, { once: true });
  return image;
}

let previewId = 0;

export function mapCreatorProfileLoader(type, id, session) {
  if (!session || !id) return undefined;
  let request;
  return () => request ??= profileService.getMapCreator(type, id).catch(error => {
    request = undefined;
    throw error;
  });
}

export function attachBasicProfilePreview(trigger, profile, loadProfile) {
  if (!profile?.fullName) return trigger;
  const wrapper = node('span', 'basic-profile-trigger');
  const preview = node('span', 'sos-user-profile basic-profile-preview');
  preview.id = `basic-profile-preview-${++previewId}`;
  preview.hidden = true;
  preview.setAttribute('popover', 'manual');
  preview.setAttribute('role', 'tooltip');
  trigger.setAttribute('aria-describedby', preview.id);
  function renderPreview(data, showAddress = false) {
    const name = node('strong', 'basic-profile-preview__name', data.fullName);
    preview.replaceChildren(profileAvatar(data), name);
    if (data.role) preview.append(node('span', 'sos-user-profile__role', data.role));
    if (showAddress)
      preview.append(node('span', 'basic-profile-preview__address', data.address || 'Address not provided'));
  }
  renderPreview(profile);
  wrapper.append(trigger, preview);

  let open = false;
  let loaded = false;
  const show = () => {
    if (open) return;
    preview.hidden = false;
    preview.showPopover?.();
    open = true;
    position();
    if (loadProfile && !loaded) {
      void loadProfile().then(fullProfile => {
        if (loaded) return;
        renderPreview(fullProfile, true);
        loaded = true;
        if (open) position();
      }).catch(() => { /* Keep the basic profile when the creator details are unavailable. */ });
    }
  };
  function position() {
    const anchor = trigger.getBoundingClientRect();
    const { width, height } = preview.getBoundingClientRect();
    const margin = 8;
    preview.style.left = `${Math.max(margin, Math.min(anchor.left, window.innerWidth - width - margin))}px`;
    const top = anchor.bottom + height + margin <= window.innerHeight
      ? anchor.bottom + margin
      : Math.max(margin, anchor.top - height - margin);
    preview.style.top = `${top}px`;
  }
  const hide = () => {
    if (!open) return;
    preview.hidePopover?.();
    preview.hidden = true;
    open = false;
  };
  trigger.addEventListener('pointerenter', event => { if (event.pointerType !== 'touch') show(); });
  trigger.addEventListener('pointerleave', hide);
  trigger.addEventListener('focus', show);
  trigger.addEventListener('blur', hide);
  trigger.addEventListener('click', show);
  trigger.addEventListener('keydown', event => { if (event.key === 'Escape') hide(); });
  return wrapper;
}

export async function openSosUserProfile(sosId, notificationId, trigger) {
  return openMiniProfile(() => profileService.getSosUser(sosId, notificationId), trigger);
}

export async function openMiniProfile(loadProfile, trigger) {
  const dialog = node('dialog', 'sos-user-profile');
  dialog.setAttribute('aria-label', 'User profile');
  const close = node('button', 'sos-user-profile__close', '×');
  close.type = 'button';
  close.setAttribute('aria-label', 'Close user profile');
  close.addEventListener('click', () => dialog.close());
  const content = node('div', 'sos-user-profile__content', 'Loading profile…');
  content.setAttribute('aria-live', 'polite');
  dialog.append(close, content);
  dialog.addEventListener('close', () => { dialog.remove(); if (trigger?.isConnected) trigger.focus(); }, { once: true });
  dialog.addEventListener('click', event => { if (event.target === dialog) {
    const rect = dialog.getBoundingClientRect();
    if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) dialog.close();
  } });
  document.body.append(dialog);
  dialog.showModal();
  async function load() {
    content.textContent = 'Loading profile…';
    try {
      const profile = await loadProfile();
      if (!dialog.isConnected) return;
      renderSosUserProfile(content, profile);
    } catch (error) {
      if (!dialog.isConnected) return;
      content.textContent = [401, 403, 404].includes(error.status) ? 'This profile is unavailable or you no longer have access.' : 'Could not load this profile.';
      if (![401, 403, 404].includes(error.status)) {
        const retry = node('button', 'btn-outline', 'Retry');
        retry.type = 'button'; retry.addEventListener('click', load); content.append(retry);
      }
    }
  }
  await load();
}

export function renderSosUserProfile(content, profile) {
  const identity = node('div', 'sos-user-profile__identity');
  identity.append(node('h2', '', profile.fullName), node('span', 'sos-user-profile__role', profile.role));
  const rows = node('dl', 'sos-user-profile__rows');
  const status = ['Active', 'Suspended'].includes(profile.status) ? profile.status : 'Inactive';
  const row = (label, value) => { rows.append(node('dt', '', label), value); };
  row('Address:', node('dd', '', profile.address || 'Not provided'));
  row('Verification:', node('dd', `sos-user-profile__verification ${profile.isVerified ? 'is-verified' : ''}`, profile.isVerified === null ? 'Not applicable' : profile.isVerified ? '✓ Verified' : '✕ Not verified'));
  row('Status:', node('dd', '', ''));
  rows.lastElementChild.append(node('span', `sos-user-profile__status is-${status.toLowerCase()}`, `● ${status}`));
  content.replaceChildren(profileAvatar(profile), identity, rows);
}

export async function createSosProfileTrigger(sosId, notificationId) {
  const button = node('button', 'sos-profile-trigger', 'View victim profile');
  button.type = 'button';
  button.addEventListener('click', () => openSosUserProfile(sosId, notificationId, button));
  try {
    const profile = await profileService.getSosUser(sosId, notificationId);
    button.replaceChildren(profileAvatar(profile), node('span', '', profile.fullName));
    button.setAttribute('aria-label', `View profile of ${profile.fullName}`);
  } catch { /* Keep an actionable label; the popup explains access/load failures and offers retry. */ }
  return button;
}
