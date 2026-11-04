// @vitest-environment jsdom
import { afterEach, expect, test, vi } from 'vitest';
import { renderAccountRows, confirmPromotion } from '../js/pages/user-management.js';
afterEach(() => document.body.replaceChildren());
const customer = { code: 'C001', fullName: 'Test User', role: 'Customer', status: 'active' };
const admin = { role: 'Administrator', loginType: 'STAFF' };
function render(account = customer, session = admin, type = 'user', callback = vi.fn()) {
  const body = document.createElement('tbody'); document.body.append(body);
  renderAccountRows(body, [account], type, vi.fn(), session, callback); return body;
}
test('active Customer has an unchecked role switch only for Administrator staff', () => {
  const body = render();
  expect(body.querySelector('[role="switch"]').getAttribute('aria-checked')).toBe('false');
  expect(body.querySelector('[role="switch"]').disabled).toBe(false);
  expect(render(customer, { role: 'Dispatcher', loginType: 'STAFF' }).querySelector('[role="switch"]')).toBeNull();
  expect(render(customer, admin, 'staff').querySelector('[role="switch"]')).toBeNull();
});
test('existing Supporters and inactive Customers cannot trigger promotion', () => {
  expect(render({ ...customer, role: 'Supporter' }).querySelector('[role="switch"]').getAttribute('aria-checked')).toBe('true');
  expect(render({ ...customer, role: 'Supporter' }).querySelector('[role="switch"]').disabled).toBe(true);
  expect(render({ ...customer, status: 'suspended' }).querySelector('[role="switch"]').disabled).toBe(true);
});
test('confirmation resolves false on Cancel and true on Promote', async () => {
  HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  HTMLDialogElement.prototype.close = function () { this.dispatchEvent(new Event('close')); };
  let result = confirmPromotion(customer);
  document.querySelector('dialog .btn-outline').click(); expect(await result).toBe(false);
  result = confirmPromotion(customer);
  expect(document.querySelector('dialog').textContent).toContain('Test User');
  document.querySelector('dialog .btn-primary').click(); expect(await result).toBe(true);
  expect(document.querySelector('dialog')).toBeNull();
});
