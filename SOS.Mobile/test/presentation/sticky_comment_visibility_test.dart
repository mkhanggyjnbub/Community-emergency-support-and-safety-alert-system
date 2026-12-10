import 'package:community_emergency_sos/presentation/widgets/sticky_comment_visibility.dart';
import 'package:flutter_test/flutter_test.dart';
import '../unit_case_titles.dart';

const reportTitles = {
  "[UT107-33] ViewComments_VisibleSectionWithComposer_RemainsActive": "[UT428-01] ExposeCommentComposerWithTheActiveSection_VisibleSectionWithComposer_RemainsActive",
  "[UT107-34] ViewComments_SectionBelowViewport_KeepsComposerHidden": "[UT428-02] ExposeCommentComposerWithTheActiveSection_SectionBelowViewport_KeepsComposerHidden",
  "[UT107-35] ViewComments_KeyboardOpens_PreservesActiveComposer": "[UT428-03] ExposeCommentComposerWithTheActiveSection_KeyboardOpens_PreservesActiveComposer"
};


void main() {
  // Chức năng: xem khung nhập bình luận. Arrange: danh sách bình luận đang hiện trong viewport.
  // Act: tính lại layout khi có composer. Assert: composer vẫn hoạt động.
  test(reportCaseTitle('[UT107-33] ViewComments_VisibleSectionWithComposer_RemainsActive', reportTitles), () {
    const composerHeight = 140.0;
    const originalViewportBottom = 600.0;
    const reducedViewportBottom = originalViewportBottom - composerHeight;

    final active = shouldShowStickyCommentComposer(
      isActive: true,
      keyboardVisible: false,
      commentsTop: 590,
      commentsBottom: 900,
      viewportTop: 100,
      viewportBottom: reducedViewportBottom,
      composerHeight: composerHeight,
    );

    expect(active, isTrue);
  });

  // Chức năng: xem khung nhập bình luận. Arrange: danh sách nằm dưới viewport gốc.
  // Act: tính vùng nhìn thấy khi có composer. Assert: composer tiếp tục ẩn.
  test(
    reportCaseTitle('[UT107-34] ViewComments_SectionBelowViewport_KeepsComposerHidden', reportTitles),
    () {
      final active = shouldShowStickyCommentComposer(
        isActive: false,
        keyboardVisible: false,
        commentsTop: 601,
        commentsBottom: 900,
        viewportTop: 100,
        viewportBottom: 600,
        composerHeight: 140,
      );

      expect(active, isFalse);
    },
  );

  // Chức năng: xem khung nhập bình luận. Arrange: composer đang hoạt động và bàn phím mở.
  // Act: tính lại viewport đã thu hẹp. Assert: composer vẫn hoạt động.
  test(reportCaseTitle('[UT107-35] ViewComments_KeyboardOpens_PreservesActiveComposer', reportTitles), () {
    final active = shouldShowStickyCommentComposer(
      isActive: true,
      keyboardVisible: true,
      commentsTop: 900,
      commentsBottom: 1200,
      viewportTop: 100,
      viewportBottom: 460,
      composerHeight: 140,
    );

    expect(active, isTrue);
  });
}
