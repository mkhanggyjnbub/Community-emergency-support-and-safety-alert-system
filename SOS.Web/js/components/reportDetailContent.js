import { reportService } from '../services/reportService.js';
import { mapService } from '../services/mapService.js';
import { openMiniProfile, profileAvatar } from './sosUserProfile.js';

function el(tag, text, cls) {
  const item = document.createElement(tag);
  if (text != null) item.textContent = text;
  if (cls) item.className = cls;
  return item;
}
function action(text, run) {
  const item = el('button', text, 'btn-outline'); item.type = 'button'; item.addEventListener('click', run); return item;
}
function facts(rows) {
  const list = el('dl', null, 'report-detail-facts');
  for (const [label, value] of rows) list.append(el('dt', label), el('dd', value == null || value === '' ? '—' : String(value)));
  return list;
}
function date(value) { return value ? new Date(value).toLocaleString() : '—'; }
function safeImage(value) {
  try { const url = new URL(value); return ['https:', 'http:', 'blob:'].includes(url.protocol) ? url.href : null; } catch { return null; }
}
function imagePreview(url, label, parentDialog) {
  const wrapper = el('div', null, 'report-evidence-item');
  const image = el('img', null, 'report-detail-image'); image.src = url; image.alt = label; image.loading = 'lazy';
  const trigger = action('Enlarge image', () => {
    const zoom = el('dialog', null, 'report-image-dialog'); zoom.setAttribute('aria-label', label); zoom.setAttribute('aria-modal', 'true');
    const close = action('Close image', () => zoom.close()); const full = el('img'); full.src = url; full.alt = label;
    zoom.append(close, full);
    const cleanup = () => { if (zoom.open) zoom.close(); zoom.remove(); };
    parentDialog.addEventListener('close', cleanup, { once: true });
    zoom.addEventListener('close', () => { parentDialog.removeEventListener('close', cleanup); zoom.remove(); if (trigger.isConnected) trigger.focus(); }, { once: true });
    zoom.addEventListener('click', event => { if (event.target === zoom) { const r = zoom.getBoundingClientRect(); if (event.clientX < r.left || event.clientX > r.right || event.clientY < r.top || event.clientY > r.bottom) zoom.close(); } });
    document.body.append(zoom); zoom.showModal(); close.focus();
  });
  image.addEventListener('error', () => { wrapper.replaceChildren(el('p', 'Image could not be loaded.', 'report-detail-message'), action('Retry image', () => wrapper.replaceWith(imagePreview(url, label, parentDialog)))); }, { once: true });
  image.addEventListener('click', () => trigger.click());
  wrapper.append(image, trigger); return wrapper;
}

// Each read-only block owns its retry state; a failed profile must not hide the review form.
export function renderReportDetailContent(host, detail, { id, dialog, signal, live, onCleanup, sosMapUrl }) {
  const r = detail.report;
  const grid = el('div', null, 'report-detail-grid');
  function card(title, column) { const section = el('section', null, 'report-detail-card'); section.append(el('h3', title)); column.append(section); return section; }
  host.append(grid);
  const targetCard = card('Target report', grid); targetCard.classList.add('report-target-card');
  const targetLayout = el('div', null, 'report-target-layout'); targetCard.append(targetLayout);
  const targetEvidence = el('section', null, 'report-target-image'); targetEvidence.setAttribute('aria-label', 'Target image'); targetLayout.append(targetEvidence);
  const targetEvidenceBody = el('div'); targetEvidence.append(targetEvidenceBody);
  const profiles = el('div', null, 'report-profile-pair'); grid.append(profiles);
  const ownerCard = card('Reported user', profiles); ownerCard.classList.add('report-owner-card');
  const reporterCard = card('Reported by', profiles); reporterCard.classList.add('report-reporter-card');
  const targetBody = el('div', null, 'report-target-data'); targetLayout.prepend(targetBody);
  const reportCard = card('Report information', grid);
  reportCard.classList.add('report-information-card');
  let reason = r.reason || '—';
  const behaviorPrefix = detail.reportedBehaviorName && `${detail.reportedBehaviorName} - `;
  if (behaviorPrefix && reason.startsWith(behaviorPrefix) && reason.slice(behaviorPrefix.length).trim()) reason = reason.slice(behaviorPrefix.length);
  const reportLayout = el('div', null, 'report-target-layout'); reportCard.append(reportLayout);
  const reportData = el('div', null, 'report-target-data'); reportLayout.append(reportData);
  reportData.append(facts([
    ['Report ID', r.reportId], ['Status', r.status === 'reviewing' ? 'pending' : r.status], ['Violation behavior', detail.reportedBehaviorName || detail.reportedBehaviorId],
    ['Created', date(r.createdAt)], ['Reviewed by', detail.reviewerName], ['Reviewed at', date(r.reviewedAt)],
  ]), el('h4', 'Reason'), el('p', reason, 'report-detail-text'));
  const evidence = el('section', null, 'report-target-image report-submitted-photos'); evidence.setAttribute('aria-label', 'Report photos');
  const photoBody = el('div'); evidence.append(photoBody); reportLayout.append(evidence);
  const statusCell = reportCard.querySelector('dl dd:nth-of-type(2)');
  const statusBadge = el('span', r.status === 'reviewing' ? 'pending' : r.status, 'report-status');
  if (['pending', 'reviewing', 'valid', 'invalid'].includes(r.status)) statusBadge.classList.add('report-status--' + r.status);
  statusCell.replaceChildren(statusBadge);
  const urls = [...new Set([detail.imageUrl, ...(detail.imageUrls || [])].filter(Boolean).map(safeImage).filter(Boolean))];
  if (urls.length) { const gallery = el('div', null, 'report-evidence-gallery'); urls.forEach((url, i) => gallery.append(imagePreview(url, `Photo supplied with report ${i + 1}`, dialog))); photoBody.append(gallery); }
  else photoBody.append(el('p', 'No photos provided.', 'account-hint'));

  function asyncBlock(container, load, render, emptyMessage, onError) {
    const body = el('div'); container.append(body); let sequence = 0;
    async function run() {
      const current = ++sequence; body.replaceChildren(el('p', 'Loading…', 'report-block-loading')); body.setAttribute('aria-busy', 'true');
      try {
        const result = await load(); if (!live() || current !== sequence) return;
        body.replaceChildren(); render(body, result);
      } catch (error) {
        if (!live() || current !== sequence) return;
        onError?.(error);
        body.replaceChildren(el('p', error.status === 404 ? emptyMessage : error.status === 403 ? 'You do not have permission to view this information.' : error.status === 401 ? 'Your session has expired. Please sign in again.' : 'Could not load this information.', 'report-detail-message'), action('Retry', run));
      } finally { if (live() && current === sequence) body.removeAttribute('aria-busy'); }
    }
    void run();
  }
  function profile(body, p, participant) {
    const trigger = action('', () => {
      void openMiniProfile(() => reportService.getParticipantProfile(id, participant, { signal }), trigger);
    });
    trigger.className = 'report-mini-profile-trigger';
    trigger.setAttribute('aria-label', `View mini profile of ${p.fullName}`);
    const identity = el('span', null, 'report-mini-profile-summary');
    identity.append(el('strong', p.fullName), el('span', p.role),
      el('span', p.isVerified == null ? 'Verification: Not applicable' : p.isVerified ? '✓ Verified' : 'Not verified'),
      el('span', `Account status: ${p.status}`));
    trigger.append(profileAvatar(p), identity); body.append(trigger);
  }
  asyncBlock(ownerCard, () => reportService.getParticipantProfile(id, 'reported', { signal }), (body, p) => profile(body, p, 'reported'), 'The reported account is unavailable or this target has no account owner.');
  asyncBlock(reporterCard, () => reportService.getParticipantProfile(id, 'reporter', { signal }), (body, p) => profile(body, p, 'reporter'), 'The reporter profile is unavailable.');
  asyncBlock(targetBody, () => {
    targetEvidenceBody.replaceChildren(el('p', 'Loading target image…', 'report-block-loading'));
    return reportService.getTarget(id, { signal });
  }, (body, target) => {
    body.append(facts([['Target type', target.type], ['Name', target.name], ['Status', target.status], ['Risk level', target.riskLevel], ['Created', date(target.createdAt)], ['Updated', date(target.updatedAt)]]));
    body.append(el('h4', 'Target content'), el('p', target.isAvailable ? target.content || 'No text content for this target.' : 'This target is no longer available.', 'report-detail-text'));
    const sosId = target.type === 'sos' && target.isAvailable ? target.id
      : target.type === 'app_user' && target.parentType === 'sos' ? target.parentId : null;
    if (sosId) {
      const url = new URL('../../pages/sos/sos-monitoring.html', import.meta.url);
      url.searchParams.set('id', sosId);
      url.hash = url.searchParams.toString();
      const link = el('a', 'View SOS request detail', 'btn-outline');
      link.href = url.href;
      body.append(link);
    }
    const mapUrl = sosMapUrl?.(target);
    if (mapUrl) {
      const link = el('a', 'View SOS location on map', 'btn-outline');
      link.href = mapUrl;
      body.append(link);
    }
    targetEvidenceBody.replaceChildren();
    const imageLoader = target.type === 'checkpoint' ? () => mapService.loadCheckpointImage(target.id)
      : target.type === 'dangerous_route' ? () => mapService.loadDangerousRouteImage(target.id)
      : target.type === 'danger_zone' ? () => mapService.loadDangerZoneImage(target.id) : null;
    // Zone photos live in separate storage, so their existing image API determines availability.
    if (target.isAvailable && imageLoader && (target.hasImage || target.type === 'danger_zone')) {
      asyncBlock(targetEvidenceBody, imageLoader, (imageBody, blob) => {
        if (!blob?.type?.startsWith('image/')) throw new Error('Invalid image');
        const url = URL.createObjectURL(blob); onCleanup(() => URL.revokeObjectURL(url)); imageBody.append(imagePreview(url, 'Target image', dialog));
      }, 'No target image available.');
    } else targetEvidenceBody.append(el('p', target.type === 'sos' ? 'No target image available.' : 'No target image available.', 'account-hint'));
  }, 'The reported target is unavailable.', () => {
    targetEvidenceBody.replaceChildren(el('p', 'Target image is unavailable. Retry loading Target report.', 'account-hint'));
  });
  const staff = el('div', null, 'report-staff-slot');
  const history = card('Status history', grid); history.classList.add('report-history-card');
  grid.append(staff);
  return { staff, history };

}
