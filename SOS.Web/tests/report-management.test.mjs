import { reportContextId } from '../js/utils/reportNavigation.js';
// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
vi.mock('../js/services/reportService.js', () => ({ reportService: { getBehaviors: vi.fn(), getPenalties: vi.fn(), getDetail: vi.fn(), getParticipantProfile: vi.fn(), updateStatus: vi.fn(), requireAccess: vi.fn() } }));
import { reportService } from '../js/services/reportService.js';
import { renderReportSubjects, renderSubjectReports, openReportDetail, reportTargetUrl, penaltyDescription } from '../js/pages/report-management.js';
beforeEach(() => {
  vi.clearAllMocks(); HTMLDialogElement.prototype.showModal = function () { this.open = true; };
  HTMLDialogElement.prototype.close = function () { this.dispatchEvent(new Event('close')); };
});
afterEach(() => document.body.replaceChildren());
const detail = { report: { reportId: 'r1', status: 'reviewing', reviewedAt: '2026-11-02T00:00:00Z', reason: '<img onerror=bad>', reporterName: 'Reporter', targetType: 'comment' }, target: { type: 'comment', id: 'c1', parentType: 'checkpoint', parentId: 'cp1', isAvailable: true, content: 'Text' }, allowedNextStatuses: ['valid', 'invalid'], history: [] };

test('[UT109-60] ReviewReport_ConfiguredPenalty_DescribesConsequences', () => {
  // Arrange: Chuẩn bị các cấu hình xử phạt khác nhau.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh hiển thị đúng loại điểm trừ hoặc đình chỉ.
  expect(penaltyDescription({ credibilityDeduction: 10 })).toContain('10 credibility points');
  expect(penaltyDescription({ supportPointDeduction: 5 })).toContain('5 Supporter points');
  expect(penaltyDescription({ suspensionMinutes: 1440 })).toContain('1440 minutes account suspension');
  expect(penaltyDescription({ isPermanentSuspension: true })).toBe('permanent account suspension');
});
test('[UT108-60] ViewReports_SubjectsInApiOrder_PreservesCountsAndRoles', () => {
  // Arrange: Chuẩn bị hai đối tượng có số báo cáo khác nhau.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh giữ thứ tự API và hiển thị đúng tên, vai trò, số lượng.
  const body = document.createElement('tbody');
  renderReportSubjects(body, [{ subjectId: '1', code: 'U1', fullName: 'Tên từ DB', role: 'Supporter', reportCount: 8, pendingCount: 5, reviewingCount: 3 }, { subjectId: '2', code: 'U2', role: 'Customer', reportCount: 2, pendingCount: 1, reviewingCount: 1 }], vi.fn());
  expect([...body.querySelectorAll('.report-count')].map(e => e.textContent)).toEqual(['8', '2']);
  expect(body.textContent).toContain('Supporter'); expect(body.textContent).toContain('Tên từ DB');
});
test('[UT108-61] ViewReports_MarkupInReason_RendersPlainText', () => {
  // Arrange: Chuẩn bị lý do chứa chuỗi giống thẻ HTML.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh chỉ hiển thị văn bản và không tạo phần tử hình ảnh.
  const body = document.createElement('tbody'); renderSubjectReports(body, [{ ...detail.report, reason: '<img src=x>' }], vi.fn());
  expect(body.querySelector('img')).toBeNull(); expect(body.textContent).toContain('<img src=x>');
});
test('[UT109-61] ReviewReport_ConfirmedWithSnapshot_SavesThenRefreshes', async () => {
  // Arrange: Prepare a pending report with an AI assessment.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh gửi kèm bản chụp và cập nhật sau khi API thành công.
  const pending = { ...detail.report, status: 'pending', reviewedAt: null };
  reportService.getDetail.mockResolvedValue({
    ...detail, report: pending,
    aiAnalysis: { matchScore: 100, confidence: 0.9, explanation: 'The record supports the allegation.', recommendation: 'review' },
  });
  reportService.updateStatus.mockResolvedValue({ status: 'valid' });
  const saved = vi.fn(); const dialog = openReportDetail('r1', saved);
  await vi.waitFor(() => expect(dialog.querySelector('form')).not.toBeNull());
  expect(dialog.querySelector('.report-ai-note').textContent).toContain('Authorized staff make the final decision.');
  expect(reportService.updateStatus).not.toHaveBeenCalled();
  dialog.querySelector('textarea').value = 'Verified evidence';
  dialog.querySelector('[data-next-status=valid]').click();
  await vi.waitFor(() => expect(document.querySelector('.account-promotion-dialog')).not.toBeNull());
  document.querySelector('.account-promotion-dialog .btn-primary').click();
  await vi.waitFor(() => expect(saved).toHaveBeenCalledOnce());
  expect(reportService.updateStatus).toHaveBeenCalledWith(pending, 'valid', 'Verified evidence');
  expect(dialog.querySelector('img')).toBeNull();
});
test('[UT109-62] ReviewReport_AutoRejected_ReopensWhenPermitted', async () => {
  // Arrange: Chuẩn bị báo cáo bị AI từ chối nhưng API cho mở lại.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh hiển thị lý do và gửi trạng thái chờ duyệt.
  const rejected = { ...detail.report, status: 'invalid', reviewNote: 'Automatically rejected.' };
  const reopened = { ...detail.report, status: 'pending', reviewNote: null };
  reportService.getDetail.mockResolvedValueOnce({
    ...detail, report: rejected, allowedNextStatuses: ['pending'],
    aiAnalysis: { matchScore: 49.9, confidence: 0.8, explanation: 'Insufficient match', recommendation: 'reject' },
  }).mockResolvedValue({ ...detail, report: reopened });
  reportService.updateStatus.mockResolvedValue({ status: 'pending' });

  const saved = vi.fn();
  const dialog = openReportDetail('r1', saved);
  const aiNote = await vi.waitFor(() => {
    const box = dialog.querySelector('.report-review-form .report-ai-note');
    expect(box).not.toBeNull();
    return box;
  });
  expect(aiNote.textContent).toContain('Authorized staff make the final decision.');
  expect(aiNote.textContent).toContain('Insufficient match');
  expect(aiNote.textContent).toContain('49.9%');
  expect(dialog.querySelector('[data-next-status=valid]')).toBeNull();
  dialog.querySelector('[data-next-status=pending]').click();
  await vi.waitFor(() => expect(document.querySelector('.account-promotion-dialog .btn-primary')).not.toBeNull());
  document.querySelector('.account-promotion-dialog .btn-primary').click();
  await vi.waitFor(() => expect(saved).toHaveBeenCalledOnce());
  expect(reportService.updateStatus).toHaveBeenCalledWith(rejected, 'pending', '');
});

test('[UT109-63] ReviewReport_ConcurrentChange_BlocksResubmission', async () => {
  // Arrange: Chuẩn bị API trả xung đột do sửa đồng thời.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh khóa gửi lại và giữ ghi chú.
  reportService.getDetail.mockResolvedValue(detail); reportService.updateStatus.mockRejectedValue(Object.assign(new Error('Conflict'), { status: 409 }));
  const dialog = openReportDetail('r1'); await vi.waitFor(() => expect(dialog.querySelector('form')).not.toBeNull());
  dialog.querySelector('textarea').value = 'Reason';
  dialog.querySelector('[data-next-status=invalid]').click();
  await vi.waitFor(() => expect(document.querySelector('.account-promotion-dialog')).not.toBeNull());
  document.querySelector('.account-promotion-dialog .btn-primary').click();
  await vi.waitFor(() => expect(dialog.textContent).toContain('Refresh details before continuing'));
  expect(dialog.querySelector('[data-next-status=invalid]').disabled).toBe(true);
  expect(dialog.querySelector('textarea').value).toBe('Reason');
});

test('[UT108-62] ViewReportDetail_ParticipantSelected_OpensMiniProfile', async () => {
  // Arrange: Chuẩn bị chi tiết báo cáo có đối tượng liên quan.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh mở hồ sơ thu gọn và giữ hộp thoại báo cáo.
  reportService.getDetail.mockResolvedValue({ ...detail, report: { ...detail.report, reporterUserId: 'user-id', reviewedByStaffId: 'staff-id' }, reviewerName: 'Reviewer' });
  reportService.getParticipantProfile.mockResolvedValue({ fullName: 'Reviewer', role: 'MapModerator', status: 'Active', address: null, isVerified: null });
  const dialog = openReportDetail('r1');
  await vi.waitFor(() => expect(dialog.querySelectorAll('.report-mini-profile-trigger').length).toBe(2));
  expect(dialog.textContent).toContain('Report ID');
  expect([...dialog.querySelectorAll('dd')].some(e => e.textContent === 'r1')).toBe(true);
  dialog.querySelectorAll('.report-mini-profile-trigger')[1].click();
  await vi.waitFor(() => expect(document.querySelector('.sos-user-profile').textContent).toContain('MapModerator'));
  expect(reportService.getParticipantProfile).toHaveBeenCalledWith('r1', 'reporter', expect.objectContaining({ signal: expect.any(AbortSignal) }));
  expect(document.querySelector('.sos-user-profile').textContent).toContain('Not applicable');
  document.querySelector('.sos-user-profile__close').click();
  expect(dialog.isConnected).toBe(true);
});

test('[UT108-63] ViewReports_Overview_HidesAccountCode', () => {
  // Arrange: Chuẩn bị danh sách có mã tài khoản và số liệu trạng thái.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh chỉ hiển thị năm cột quy định và ẩn mã.
  const body = document.createElement('tbody');
  renderReportSubjects(body, [{ code: 'HIDDEN-CODE', fullName: 'Test', email: 'test@example.invalid', role: 'Customer', reportCount: 3, pendingCount: 2, reviewingCount: 1 }], vi.fn());
  expect(body.querySelectorAll('td').length).toBe(5);
  expect(body.textContent).not.toContain('HIDDEN-CODE');
});
test('[UT108-64] ViewReportDetail_TargetAvailability_ControlsMapLink', () => {
  // Arrange: Chuẩn bị đối tượng có thể xem hoặc đã bị ẩn.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh chỉ tạo đường dẫn bản đồ nếu đối tượng còn hiện diện.
  const url = new URL(reportTargetUrl('report1', { type: 'checkpoint', isAvailable: true }));
  expect(url.pathname).toContain('/pages/map/map.html'); expect(url.searchParams.get('reportId')).toBe('report1');
  expect(reportTargetUrl('report1', { type: 'checkpoint', isAvailable: false })).toBeNull();
});

test('[UT108-65] ViewReportDetail_QueryRemoved_PreservesMapContext', () => {
  // Arrange: Chuẩn bị chuyển hướng làm mất tham số truy vấn.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh dùng fragment để giữ mã báo cáo và đọc được dạng cũ.
  const original = new URL(reportTargetUrl('report1', { type: 'checkpoint', isAvailable: true }));
  expect(original.hash).toBe('#reportId=report1');
  expect(reportContextId('', original.hash)).toBe('report1');
  expect(reportContextId('?reportId=legacy', '')).toBe('legacy');
});

test('[UT109-64] ReviewReport_BehaviorSelected_LoadsApplicablePenalties', async () => {
  // Arrange: Chuẩn bị chưa chọn hành vi vi phạm.
  // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
  // Assert: Xác minh khóa danh sách hình phạt đến khi chọn hành vi.
  reportService.getDetail.mockResolvedValue({ ...detail, canDeductCredibility: true });
  reportService.getBehaviors.mockResolvedValue([{ behaviorId: 'b1', behaviorName: 'False information' }]);
  reportService.getPenalties.mockResolvedValue([{ penaltyId: 'p1', penaltyName: 'Warning', credibilityDeduction: 10 }]);
  const dialog = openReportDetail('r1');
  await vi.waitFor(() => expect(dialog.querySelectorAll('select').length).toBe(2));
  const [behavior, penalty] = dialog.querySelectorAll('select');
  await vi.waitFor(() => expect(behavior.disabled).toBe(false));
  expect(penalty.disabled).toBe(true);
  expect(penalty.textContent).toContain('Select a violation behavior first');
  behavior.value = 'b1'; behavior.dispatchEvent(new Event('change'));
  await vi.waitFor(() => expect(penalty.disabled).toBe(false));
  expect(reportService.getPenalties).toHaveBeenCalledWith('b1');
  penalty.value = 'p1'; penalty.dispatchEvent(new Event('change'));
  expect(penalty.value).toBe('p1');
  expect(dialog.textContent).toContain('up to 10 credibility points');
});
