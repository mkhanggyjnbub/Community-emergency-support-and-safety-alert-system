// @vitest-environment jsdom
import { test, expect, vi } from 'vitest';
import { readFileSync, existsSync } from 'node:fs';
vi.mock('../js/services/accountService.js', () => ({ accountService: { requireAccess: vi.fn(), fetchAccounts: vi.fn() } }));
vi.mock('../js/services/authService.js', () => ({ loginPage: () => '/login' }));
import { accountService } from '../js/services/accountService.js';
import { mountAccountManagement } from '../js/pages/user-management.js';

test('live list keeps applied filters and page, ignores other tab and stops on logout', async () => {
  vi.useFakeTimers();
  document.body.innerHTML = readFileSync(existsSync('SOS.Web/pages/user/user-management.html') ? 'SOS.Web/pages/user/user-management.html' : 'pages/user/user-management.html', 'utf8').replace(/<script[^>]*>[\s\S]*?<\/script>/g, '');
  accountService.requireAccess.mockResolvedValue({ role: 'Dispatcher', loginType: 'STAFF' });
  accountService.fetchAccounts.mockResolvedValue({ items: [{ code: 'U1', fullName: 'Before', email: 'a@example.test', role: 'Customer', status: 'active' }], totalCount: 60 });
  const stop = await mountAccountManagement();
  try {
    document.getElementById('searchAccount').value = 'applied';
    document.getElementById('statusFilter').value = 'active';
    document.getElementById('btnFilterSearch').click();
    await vi.advanceTimersByTimeAsync(1);
    document.getElementById('nextPage').click();
    await vi.advanceTimersByTimeAsync(1);
    document.getElementById('searchAccount').value = 'draft not submitted';
    accountService.fetchAccounts.mockResolvedValue({ items: [{ code: 'U1', fullName: 'Updated', email: 'a@example.test', role: 'Supporter', status: 'active', hasEkyc: true }], totalCount: 60 });
    document.dispatchEvent(new CustomEvent('sos:account-changed', { detail: { accountType: 'user' } }));
    await vi.advanceTimersByTimeAsync(300);
    expect(accountService.fetchAccounts).toHaveBeenLastCalledWith('user', expect.objectContaining({ page: 2, search: 'applied', status: 'active' }), expect.anything());
    expect(document.getElementById('accountTableBody').textContent).toContain('Updated');
    expect(document.getElementById('accountTableBody').textContent).toContain('Confirmed');
    const count = accountService.fetchAccounts.mock.calls.length;
    document.dispatchEvent(new CustomEvent('sos:account-changed', { detail: { accountType: 'staff' } }));
    await vi.advanceTimersByTimeAsync(300);
    expect(accountService.fetchAccounts).toHaveBeenCalledTimes(count);
    document.dispatchEvent(new Event('sos:logout'));
    document.dispatchEvent(new Event('sos:account-sync'));
    await vi.advanceTimersByTimeAsync(300);
    expect(accountService.fetchAccounts).toHaveBeenCalledTimes(count);
  } finally { stop(); document.body.replaceChildren(); vi.useRealTimers(); }
});
