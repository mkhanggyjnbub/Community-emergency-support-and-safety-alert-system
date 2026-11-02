// @vitest-environment jsdom
import { afterEach, expect, test, vi } from 'vitest';
import { fitProfileEditor, validateProfileEditor } from '../js/components/profileEditor.js';

afterEach(() => { document.body.replaceChildren(); vi.restoreAllMocks(); });
function modal() {
  document.body.innerHTML = `<div data-component="navbar"></div><div id="modal">
    <input id="modalFirstName" value="Khoa"><input id="modalLastName" value="Đỗ Đăng">
    <input id="modalContactPhone" value="0912345678"><select id="modalGender"><option value="Male">Male</option></select>
    <input type="date" id="modalDob" value="2000-01-01"></div>`;
  return document.querySelector('#modal');
}
test.each(['modalFirstName', 'modalLastName', 'modalContactPhone', 'modalGender', 'modalDob'])('missing %s prevents saving', (id) => {
  const root = modal(); root.querySelector(`#${id}`).value = '';
  expect(validateProfileEditor(root)).toBe(false);
});
test('complete fields pass; malformed phone is rejected', () => {
  const root = modal(); expect(validateProfileEditor(root)).toBe(true);
  root.querySelector('#modalContactPhone').value = 'abc';
  expect(validateProfileEditor(root)).toBe(false);
});
test('editor reserves the visible navbar height when fitting the popup', () => {
  const root = modal();
  vi.spyOn(document.querySelector('[data-component="navbar"]'), 'getBoundingClientRect').mockReturnValue({ bottom: 120 });
  fitProfileEditor(root);
  expect(root.style.getPropertyValue('--profile-nav-bottom')).toBe('120px');
});
