import 'package:community_emergency_sos/presentation/widgets/sticky_comment_visibility.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('composer layout does not deactivate a visible comment section', () {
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

  test(
    'composer stays hidden when comments are below the original viewport',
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

  test('visible composer remains active while the keyboard is open', () {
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
