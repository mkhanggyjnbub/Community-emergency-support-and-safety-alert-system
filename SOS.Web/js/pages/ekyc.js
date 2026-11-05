import { ekycService } from '../services/ekycService.js';
const names = { 'card-front-liveness': 'Document front photo check', 'card-back-liveness': 'Document back photo check', ocr: 'OCR extraction', 'face-liveness': 'Selfie photo liveness check', 'face-compare': 'Face-to-document photo comparison' };
const labels = { draft:'Ready to submit', processing:'Processing photos', completed:'Completed', error:'Could not complete', legacy:'Existing record', pending:'Not yet verified', inconclusive:'Unable to verify', approved:'Approved', rejected:'Not approved', demo_only:'Demo only', DemoOnly:'Demo only', Extracted:'Text extracted' };
function node(tag, text, cls) { const e = document.createElement(tag); if (text != null) e.textContent = text; if (cls) e.className = cls; return e; }
export function renderEkycResult(result) {
  const panel = node('section', null, 'ekyc-panel'); panel.append(node('h2', 'Verification result'), node('span', result.provider === 'Mock' ? 'Mock · Demo only' : result.provider, 'ekyc-mode'));
  panel.append(node('p', `Processing: ${labels[result.processingState] || result.processingState} · Checks: ${labels[result.checkOutcome] || result.checkOutcome} · Decision: ${labels[result.decisionState] || result.decisionState}`));
  panel.append(node('p', result.guidance, result.provider === 'Mock' ? 'ekyc-warning' : ''));
  if (result.errorCode) panel.append(node('p', `Support reference: ${result.errorCode}`, 'ekyc-warning'));
  for (const step of result.steps) { const icon = { Passed:'✓', Failed:'×', Inconclusive:'!', Extracted:'i', DemoOnly:'•' }[step.status] || '?'; const row = node('div', null, 'ekyc-step'), verdict = node('strong', `${icon} ${labels[step.status] || step.status}`); verdict.dataset.status = step.status; row.append(node('span', names[step.name] || 'Verification check'), verdict); panel.append(row); }
  panel.append(node('p', 'OCR text and original photos are not retained by this application. A photo match is not, by itself, identity approval. No chip/C06 verification or challenge-based liveness is performed.'));
  return panel;
}
export async function mountEkyc(root = document) {
  const page = root.getElementById('ekycPage'); if (!page) return;
  const content = root.getElementById('ekycContent'), message = root.getElementById('ekycMessage');
  let generation = 0, cameraGeneration = 0, disposed = false, timer, stream, video, busy = false, session = null, requestId = crypto.randomUUID(), config;
  const photos = { front: null, back: null, selfie: null }, previews = {}, captureButtons = [];
  function button(text, action, primary = false) { const b = node('button', text, primary ? 'ekyc-primary' : ''); b.type = 'button'; b.addEventListener('click', action); return b; }
  function stopCamera() { cameraGeneration++; stream?.getTracks().forEach(t => t.stop()); stream = null; if(video) { video.srcObject = null; video.hidden = true; } }
  function clearPhotos() { stopCamera(); for (const slot of Object.keys(photos)) { photos[slot] = null; if (previews[slot]) { URL.revokeObjectURL(previews[slot].src); previews[slot].removeAttribute('src'); previews[slot].hidden = true; } } }
  function cleanup() { generation++; disposed = true; clearTimeout(timer); clearPhotos(); content.replaceChildren(); }
  window.addEventListener('pagehide', cleanup, { once: true }); document.addEventListener('sos:logout', cleanup, { once: true });
  try { await ekycService.requireAccess(); config = await ekycService.configuration(); }
  catch (e) { message.textContent = e.message; return; }
  if (disposed) return;
  if (!config.available) { message.textContent = 'Identity verification setup is pending. Please contact support.'; return; }
  const panel = node('section', null, 'ekyc-panel'); panel.append(node('span', config.demoOnly ? 'Mock · Demo only' : 'VNPT · Automatic verification', 'ekyc-mode'), node('p', config.notice));
  panel.append(node('p', `Up to ${config.attemptsPerDay ?? 3} attempts per 24 hours. Wait at least ${config.cooldownSeconds ?? 60} seconds between attempts. Processing can continue in the background for several minutes.`));
  const consentLabel = node('label', null, 'ekyc-consent'), consent = node('input'); consent.type = 'checkbox'; consentLabel.append(consent, node('span', 'I have read the notice and consent to processing my document photos and selfie for these checks.'));
  panel.append(consentLabel);
  const grid = node('div', null, 'ekyc-photos'); video = node('video', null, 'ekyc-camera'); video.autoplay = true; video.muted = true; video.playsInline = true; video.hidden = true;
  let activeSlot;
  const capture = button('Capture photo', async () => {
    if (!stream || busy || !activeSlot || !video.videoWidth) return;
    const canvas = document.createElement('canvas'), scale = Math.min(1, 1800 / video.videoWidth);
    canvas.width = Math.round(video.videoWidth * scale); canvas.height = Math.round(video.videoHeight * scale); canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
    const slot = activeSlot, blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', .88));
    if (disposed || busy || !blob) return; photos[slot] = blob;
    if (previews[slot].src) URL.revokeObjectURL(previews[slot].src); previews[slot].src = URL.createObjectURL(blob); previews[slot].hidden = false;
    stopCamera(); video.hidden = capture.hidden = true; update();
  }); capture.hidden = true;
  for (const [slot, label] of [['front', 'ID card front'], ['back', 'ID card back'], ['selfie', 'Selfie']]) {
    const box = node('div', null, 'ekyc-photo'), preview = node('img'); preview.alt = label; preview.hidden = true; previews[slot] = preview;
    const open = button('Take photo', async () => {
      if (busy || !consent.checked) return; stopCamera(); const cameraRequest = cameraGeneration; message.textContent = '';
      try {
        if (!navigator.mediaDevices?.getUserMedia) throw new Error();
        const media = await navigator.mediaDevices.getUserMedia({ video: { facingMode: slot === 'selfie' ? 'user' : 'environment' }, audio: false });
        if (disposed || busy || cameraRequest !== cameraGeneration) { media.getTracks().forEach(t => t.stop()); return; }
        stream = media; activeSlot = slot; video.srcObject = media; video.hidden = capture.hidden = false; await video.play();
      } catch { message.textContent = 'Camera access is unavailable. Allow camera permission and use HTTPS or localhost.'; }
    }); captureButtons.push(open); box.append(node('strong', label), preview, open); grid.append(box);
  }
  const resultBox = node('div');
  const submit = button('Submit verification', async () => {
    if (busy || !consent.checked || Object.values(photos).some(p => !p)) return;
    let uncertain = false; busy = true; stopCamera(); update(); message.textContent = 'Submitting photos…';
    try {
      if (!session || session.processingState !== 'draft') session = await ekycService.create(requestId, config.consentVersion, config.provider);
      await ekycService.submit(session.verificationId, photos); clearPhotos(); uncertain = !await refresh();
    } catch (e) { if (session) uncertain = !await refresh(); message.textContent = `${e.message} Refresh session status before retrying.`; }
    finally { busy = uncertain || session?.processingState === 'processing'; update(); }
  }, true);
  const refreshButton = button('Refresh status', () => void refresh());
  const reset = button('Start new attempt', () => { if (busy || session?.isVerified) return; generation++; session = null; requestId = crypto.randomUUID(); consent.checked = false; clearPhotos(); resultBox.replaceChildren(); update(); });
  function update() { const locked = busy || session?.isVerified || !!session && session.processingState !== 'draft'; consent.disabled = locked; capture.disabled = locked || !consent.checked; captureButtons.forEach(b => b.disabled = locked || !consent.checked); submit.disabled = locked || !consent.checked || Object.values(photos).some(p => !p); reset.disabled = busy || session?.isVerified; }
  consent.addEventListener('change', () => { if(!consent.checked) stopCamera(); update(); }); const actions = node('div', null, 'ekyc-actions'); actions.append(submit, refreshButton, reset);
  panel.append(grid, video, capture, actions); content.append(panel, resultBox);
  async function refresh() {
    clearTimeout(timer); const selected = ++generation;
    try {
      const result = session ? await ekycService.get(session.verificationId) : await ekycService.latest(); if (disposed || selected !== generation) return false;
      session = result; resultBox.replaceChildren(...(result ? [renderEkycResult(result)] : [])); message.textContent = '';
      busy = result?.processingState === 'processing'; update();
      if (busy) { clearPhotos(); timer = setTimeout(refresh, 2500); } return true;
    } catch (e) { if (!disposed) message.textContent = `${e.message} Use Refresh status to check the same session.`; return false; }
  }
  update(); await refresh();
}
if (document.getElementById('ekycPage')) void mountEkyc();
