// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { openPersonalQr, personalQrDataUrl } from '../js/components/personalQr.js';
import { profileService } from '../js/services/profileService.js';

const profile = { fullName: 'Sample Supporter', connectionCode: 'S-0123456789abcdef0123456789abcdef' };

beforeEach(() => {
  HTMLDialogElement.prototype.showModal ??= function () { this.open = true; };
});

afterEach(() => {
  document.querySelector('.personal-qr-dialog')?.dispatchEvent(new Event('close'));
  document.body.replaceChildren();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

// Mục đích: hiển thị payload QR đầy đủ và sao chép chính xác connection code.
test('[UT096-01] ViewPersonalQr_CompleteCode_CopiesExactPayload', async () => {
  // Arrange: Profile có connection code và clipboard giả lập ghi lại nội dung.
  const writeText = vi.fn().mockResolvedValue(undefined);
  vi.stubGlobal('navigator', { clipboard: { writeText } });
  const getProfile = vi.spyOn(profileService, 'getProfile');
  const trigger = document.body.appendChild(document.createElement('button'));
  // Act: Mở hộp QR từ profile đã tải.
  const dialog = openPersonalQr(trigger, profile);
  const code = dialog.querySelector('.personal-qr-dialog__code');
  const copy = code.querySelector('button');

  // Assert: QR và nút sao chép chứa đủ mã, không tải profile lần nữa.
  expect(getProfile).not.toHaveBeenCalled();
  expect(code.textContent).toBe(profile.connectionCode);
  expect(dialog.querySelector('img').src).toBe(personalQrDataUrl(profile.connectionCode));
  expect(copy.previousSibling.textContent).toBe(profile.connectionCode.at(-1));
  expect(copy.getAttribute('aria-label')).toBe('Copy connection code');
  expect(copy.textContent).toBe('');
  expect(copy.querySelector('svg')).not.toBeNull();

  copy.click();
  await vi.waitFor(() => expect(dialog.querySelector('[role="status"]').textContent).toBe('Connection code copied.'));
  expect(writeText).toHaveBeenCalledExactlyOnceWith(profile.connectionCode);
});

// Mục đích: gợi ý sao chép thủ công nếu clipboard từ chối quyền.
test('[UT096-02] ViewPersonalQr_ClipboardDenied_ShowsManualCopyFeedback', async () => {
  // Arrange: Clipboard giả lập báo lỗi quyền truy cập.
  const writeText = vi.fn().mockRejectedValue(new Error('Permission denied'));
  vi.stubGlobal('navigator', { clipboard: { writeText } });
  vi.spyOn(profileService, 'getProfile').mockResolvedValue(profile);
  // Act: Mở QR và nhấn sao chép.
  const dialog = openPersonalQr();

  await vi.waitFor(() => expect(dialog.querySelector('.personal-qr-dialog__copy')).not.toBeNull());
  dialog.querySelector('.personal-qr-dialog__copy').click();

  // Assert: Hiển thị hướng dẫn sao chép thủ công và giữ nguyên mã.
  await vi.waitFor(() => expect(dialog.querySelector('[role="status"].is-error')?.textContent).toMatch(/copy it manually/));
  expect(dialog.querySelector('.personal-qr-dialog__code').textContent).toBe(profile.connectionCode);
});
