// @vitest-environment jsdom
import { test, expect, vi, afterEach } from 'vitest';
import { readFileSync } from 'node:fs';
import { mountSidebar } from '../js/components/sidebar.js';

afterEach(() => { vi.unstubAllGlobals(); document.body.replaceChildren(); });

for (const role of ['Administrator', 'Dispatcher', 'MapModerator']) {
  test(`${role} sees only authorized staff navigation`, async () => {
    const template = readFileSync('components/layout/staff-sidebar.html', 'utf8');
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: true, text: async () => template })));
    const sidebar = document.createElement('aside'); document.body.append(sidebar);
    await mountSidebar(sidebar, { role, loginType: 'STAFF' });
    expect(sidebar.querySelector('[data-nav-path="/pages/dashboard/dashboard.html"]')).not.toBeNull();
    expect(sidebar.querySelectorAll('[data-dispatcher-only]').length).toBe(role === 'Dispatcher' ? 1 : 0);
    for (const selector of ['[data-account-management]', '[data-system-log]'])
      expect(Boolean(sidebar.querySelector(selector))).toBe(role === 'Administrator');
    expect(Boolean(sidebar.querySelector('[data-statistics-management]'))).toBe(['Administrator', 'MapModerator'].includes(role));
    for (const selector of ['[data-supporter-registration-management]', '[data-supporter-coordination]'])
      expect(Boolean(sidebar.querySelector(selector))).toBe(role === 'Dispatcher');
    expect(sidebar.querySelector('[data-report-management]')).not.toBeNull();
  });
}
