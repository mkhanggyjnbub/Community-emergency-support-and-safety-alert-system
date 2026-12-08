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

// Mục đích: xác minh ViewUserProfile_ValidData_ShowsPermittedFields khi hồ sơ có tên, địa chỉ, vai trò, eKYC.
// Arrange: hồ sơ có tên, địa chỉ, vai trò, eKYC. Act: hiển thị hồ sơ. Assert: giữ dữ liệu gốc và ẩn dữ liệu liên hệ.
test('[UT135-03] ViewUserProfile_ValidData_ShowsPermittedFields', () => {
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

// Mục đích: xác minh ViewUserProfile_InactiveStatus_ShowsCorrectStateSafely khi tài khoản Suspended/Inactive chưa xác minh.
// Arrange: tài khoản Suspended/Inactive chưa xác minh. Act: hiển thị hồ sơ. Assert: trạng thái đúng và tên nhập vào không thành mã HTML.
test('[UT135-04] ViewUserProfile_InactiveStatus_ShowsCorrectStateSafely', () => {
  for (const status of ['Suspended', 'Inactive']) {
    const content = new Element('div');
    renderSosUserProfile(content, { ...sample, fullName: '<script>test</script>', status, isVerified: false });
    assert.ok(all(content).some(item => item.textContent === '✕ Not verified'));
    assert.ok(all(content).some(item => item.className?.includes(`is-${status.toLowerCase()}`)));
    assert.ok(all(content).some(item => item.textContent === '<script>test</script>'));
    assert.equal(all(content).some(item => item.tag === 'script'), false);
  }
});

// Mục đích: xác minh ViewUserProfile_UnsafeAvatar_UsesLocalInitials khi avatar thiếu hoặc URL không an toàn.
// Arrange: avatar thiếu hoặc URL không an toàn. Act: hiển thị ảnh đại diện. Assert: dùng ảnh chữ cái cục bộ.
test('[UT135-05] ViewUserProfile_UnsafeAvatar_UsesLocalInitials', () => {
  for (const avatarUrl of [null, 'javascript:alert(1)']) {
    const image = profileAvatar({ ...sample, avatarUrl });
    assert.ok(image.src.startsWith('data:image/svg+xml'));
  }
});
