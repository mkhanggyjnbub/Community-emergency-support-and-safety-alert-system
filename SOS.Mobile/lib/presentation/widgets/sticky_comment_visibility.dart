bool shouldShowStickyCommentComposer({
  required bool isActive,
  required bool keyboardVisible,
  required double commentsTop,
  required double commentsBottom,
  required double viewportTop,
  required double viewportBottom,
  required double composerHeight,
}) {
  if (keyboardVisible && isActive) return true;

  // Reconstruct the viewport height from before the composer occupied space.
  // This keeps the visibility result stable across the composer's own layout.
  final effectiveViewportBottom =
      viewportBottom + (isActive ? composerHeight : 0);
  return commentsBottom > viewportTop && commentsTop < effectiveViewportBottom;
}
