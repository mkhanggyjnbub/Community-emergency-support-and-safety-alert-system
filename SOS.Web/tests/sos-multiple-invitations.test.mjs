// @vitest-environment jsdom
import { test, expect, vi } from 'vitest';
import { readFileSync } from 'node:fs';
import { mountSosMonitoringPage } from '../js/pages/sosMonitoringPage.js';

test('Dispatcher sends more invitations than places in one selection', async () => {
  document.body.innerHTML = readFileSync('SOS.Web/pages/sos/sos-monitoring.html', 'utf8');
  const dialog = document.querySelector('dialog');
  dialog.showModal = () => { dialog.open = true; }; dialog.close = () => { dialog.open = false; };
  const item = { sosRequestId: 'sos', requesterName: 'Customer', status: 'pending', triggeredAt: new Date().toISOString() };
  const services = {
    listMonitoringRequests: vi.fn(async () => [item]),
    getTracking: vi.fn(async () => ({ ...item, supporters: [] })),
    listSupporterCandidates: vi.fn(async () => [1, 2, 3, 4, 5].map(id => ({ supporterUserId: String(id), fullName: `Supporter ${id}`, canInvite: true, isReadyToHelp: true, isOnline: true }))),
    inviteSupporter: vi.fn(async (sosRequestId, supporterUserId) => ({ sosRequestId, supporterUserId })),
  };
  const settle = async () => { await new Promise(resolve => setTimeout(resolve, 0)); };
  const page = mountSosMonitoringPage(document.querySelector('[data-feature="sos-monitoring"]'), services);
  try {
    await settle(); document.querySelector('.sos-choose-supporter').click(); await settle();
    const choices = [...document.querySelectorAll('.supporter-candidate input')];
    expect(choices).toHaveLength(5);
    choices.forEach(input => { expect(input.type).toBe('checkbox'); input.click(); });
    document.querySelector('[data-supporter-picker-form]').dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
    expect(services.inviteSupporter).toHaveBeenCalledTimes(5);
    expect(document.querySelector('[data-supporter-picker-status]').textContent).toContain('5 invitation(s)');
  } finally { page.dispose(); document.body.replaceChildren(); }
});
