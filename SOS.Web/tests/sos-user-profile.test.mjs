import { test } from 'vitest';
import assert from 'node:assert/strict';

class Element {
  constructor(tag) { this.tag = tag; this.children = []; this.textContent = ''; }
  append(...items) { this.children.push(...items); }
  replaceChildren(...items) { this.children = items; }
  addEventListener() {}
  get lastElementChild() { return this.children.at(-1); }
}
const { renderSosUserProfile, profileAvatar } = await import('../js/components/sosUserProfile.js');
globalThis.document = { createElement: tag => new Element(tag) };
const sample = { fullName: 'Nguyễn Minh Ánh', address: 'Phường Tân Phú, Quận 7', role: 'Supporter', status: 'Active', isVerified: true };
function all(element) { return [element, ...element.children.flatMap(all)]; }

test('popup preserves original names and addresses and includes no legend or contact data', () => {
  const content = new Element('div');
  renderSosUserProfile(content, sample);
  const texts = all(content).map(item => item.textContent);
  assert.ok(texts.includes(sample.fullName));
  assert.ok(texts.includes(sample.address));
  assert.ok(texts.includes('✓ Verified'));
  assert.ok(texts.includes('Supporter'));
  assert.equal(texts.includes('Các trạng thái'), false);
  assert.equal(all(content).filter(item => item.className?.includes('is-active')).length, 1);
});

test('suspended and inactive use their own status classes and missing eKYC is not verified', () => {
  for (const status of ['Suspended', 'Inactive']) {
    const content = new Element('div');
    renderSosUserProfile(content, { ...sample, fullName: '<script>test</script>', status, isVerified: false });
    assert.ok(all(content).some(item => item.textContent === '✕ Not verified'));
    assert.ok(all(content).some(item => item.className?.includes(`is-${status.toLowerCase()}`)));
    assert.ok(all(content).some(item => item.textContent === '<script>test</script>'));
    assert.equal(all(content).some(item => item.tag === 'script'), false);
  }
});

test('unsafe or missing avatar uses local initials', () => {
  for (const avatarUrl of [null, 'javascript:alert(1)']) {
    const image = profileAvatar({ ...sample, avatarUrl });
    assert.ok(image.src.startsWith('data:image/svg+xml'));
  }
});
