import 'package:flutter_test/flutter_test.dart';

import 'package:community_emergency_sos/data/repositories/comment_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/comment_model.dart';
import 'package:community_emergency_sos/providers/comment_provider.dart';
import '../unit_case_titles.dart';

const reportTitles = {
  "[UT107-26] CreateComment_SuccessWithoutCooldown_UsesTenSecondFallback": "[UT432-01] Create_SuccessWithoutCooldown_UsesTenSecondFallback",
  "[UT107-27] CreateComment_ModerationHidesContent_AcknowledgesWithoutPublicListing": "[UT432-02] Create_ModerationHidesContent_AcknowledgesWithoutPublicListing",
  "[UT107-28] CreateComment_ModerationUnavailable_PreservesDraftWithoutCooldown": "[UT432-03] Create_ModerationUnavailable_PreservesDraftWithoutCooldown",
  "[UT107-29] CreateComment_RateLimited_UsesServerDelayAndBlocksRepeatTap": "[UT432-04] Create_RateLimited_UsesServerDelayAndBlocksRepeatTap",
  "[UT107-30] CreateComment_DuplicateContent_OffersEditWithoutCooldown": "[UT432-05] Create_DuplicateContent_OffersEditWithoutCooldown",
  "[UT107-31] CreateComment_OneSecondRetry_UsesSingularMessage": "[UT432-06] Create_OneSecondRetry_UsesSingularMessage"
};


void main() {
  const target = CommentTarget('checkpoint', 'target-1');

  // Chức năng: tạo bình luận. Arrange: repository trả bình luận thành công không kèm cooldown.
  // Act: gửi nội dung. Assert: provider áp dụng cooldown dự phòng 10 giây và chỉ gọi repository một lần.
  test(
    reportCaseTitle('[UT107-26] CreateComment_SuccessWithoutCooldown_UsesTenSecondFallback', reportTitles),
    () async {
      final repository = _CommentRepository();
      final provider = CommentProvider(repository)..target = target;

      expect(await provider.create('Comment'), isTrue);
      expect(provider.isCommentCooldownActive, isTrue);
      expect(provider.commentCooldownSeconds, inInclusiveRange(9, 10));
      expect(repository.createCalls, 1);

      provider.dispose();
    },
  );

  // Chức năng: tạo bình luận bị ẩn. Arrange: repository trả status hidden.
  // Act: gửi bình luận. Assert: thông báo đã lưu nhưng không thêm vào danh sách công khai.
  test(
    reportCaseTitle('[UT107-27] CreateComment_ModerationHidesContent_AcknowledgesWithoutPublicListing', reportTitles),
    () async {
      final repository = _CommentRepository(status: 'hidden');
      final provider = CommentProvider(repository)..target = target;

      expect(await provider.create('Hidden content'), isTrue);
      expect(provider.comments, isEmpty);
      expect(provider.totalCount, 0);
      expect(
        provider.errorMessage,
        'Your comment was saved but hidden for violating community guidelines.',
      );
      expect(provider.isCommentCooldownActive, isTrue);
      provider.dispose();
    },
  );

  // Chức năng: tạo bình luận khi kiểm duyệt lỗi. Arrange: repository trả lỗi 503.
  // Act: gửi bình luận. Assert: giữ nội dung để thử lại và không kích hoạt cooldown.
  test(
    reportCaseTitle('[UT107-28] CreateComment_ModerationUnavailable_PreservesDraftWithoutCooldown', reportTitles),
    () async {
      final repository = _CommentRepository(
        createError: const AppFailure(
          FailureKind.network,
          'Comment moderation is temporarily unavailable. Please try again.',
          statusCode: 503,
          code: 'COMMENT_MODERATION_UNAVAILABLE',
        ),
      );
      final provider = CommentProvider(repository)..target = target;

      expect(await provider.create('Keep this draft'), isFalse);
      expect(provider.comments, isEmpty);
      expect(provider.totalCount, 0);
      expect(provider.isCommentCooldownActive, isFalse);
      expect(provider.errorMessage, contains('temporarily unavailable'));
      provider.dispose();
    },
  );

  // Chức năng: giới hạn tạo bình luận. Arrange: máy chủ trả 429 và Retry-After 23 giây.
  // Act: gửi rồi thử bấm lại. Assert: hiển thị thời gian chờ và chỉ gọi repository một lần.
  test(reportCaseTitle('[UT107-29] CreateComment_RateLimited_UsesServerDelayAndBlocksRepeatTap', reportTitles), () async {
    final repository = _CommentRepository(
      createError: const AppFailure(
        FailureKind.network,
        'Limited',
        statusCode: 429,
        code: 'COMMENT_RATE_LIMIT_EXCEEDED',
        retryAfterSeconds: 23,
      ),
    );
    final provider = CommentProvider(repository)..target = target;

    expect(await provider.create('Keep this draft'), isFalse);
    expect(provider.isCommentCooldownActive, isTrue);
    expect(provider.commentCooldownSeconds, inInclusiveRange(22, 23));
    expect(provider.errorMessage, contains('23 seconds'));
    expect(await provider.create('Keep this draft'), isFalse);
    expect(repository.createCalls, 1);

    provider.dispose();
  });

  // Chức năng: chống bình luận trùng. Arrange: máy chủ trả lỗi DUPLICATE_COMMENT.
  // Act: gửi nội dung trùng. Assert: gợi ý chỉnh sửa và không khóa cooldown.
  test(reportCaseTitle('[UT107-30] CreateComment_DuplicateContent_OffersEditWithoutCooldown', reportTitles), () async {
    final repository = _CommentRepository(
      createError: const AppFailure(
        FailureKind.conflict,
        'Duplicate',
        statusCode: 409,
        code: 'DUPLICATE_COMMENT',
      ),
    );
    final provider = CommentProvider(repository)..target = target;

    expect(await provider.create('Duplicate draft'), isFalse);
    expect(
      provider.errorMessage,
      contains('Please edit it before trying again.'),
    );
    expect(provider.isCommentCooldownActive, isFalse);

    provider.dispose();
  });

  // Chức năng: thông báo giới hạn bình luận. Arrange: máy chủ trả Retry-After một giây.
  // Act: gửi nội dung. Assert: hiển thị đúng đơn vị số ít trong thông báo.
  test(reportCaseTitle('[UT107-31] CreateComment_OneSecondRetry_UsesSingularMessage', reportTitles), () async {
    final repository = _CommentRepository(
      createError: const AppFailure(
        FailureKind.network,
        'Limited',
        statusCode: 429,
        retryAfterSeconds: 1,
      ),
    );
    final provider = CommentProvider(repository)..target = target;

    expect(await provider.create('Keep this draft'), isFalse);
    expect(
      provider.errorMessage,
      'You are posting comments too quickly. Please try again in 1 second.',
    );
    provider.dispose();
  });
}

class _CommentRepository implements CommentRepository {
  _CommentRepository({this.createError, this.status = 'published'});

  final Object? createError;
  final String status;
  int createCalls = 0;

  @override
  Future<MapComment> create(CommentTarget target, String content) async {
    createCalls++;
    if (createError != null) throw createError!;
    final now = DateTime.now().toUtc();
    return MapComment(
      id: 'comment-$createCalls',
      targetType: target.type,
      targetId: target.id,
      content: content,
      author: const CommentAuthor(
        userId: 'user-1',
        fullName: 'Test User',
        userType: 'Customer',
      ),
      createdAt: now,
      updatedAt: now,
      canDelete: true,
      canReport: false,
      status: status,
    );
  }

  @override
  Future<void> delete(String commentId) async {}

  @override
  Future<CommentPage> list(
    CommentTarget target, {
    required int page,
    required int pageSize,
    required String sort,
  }) async => CommentPage(
    items: const [],
    totalCount: 0,
    page: page,
    pageSize: pageSize,
    totalPages: 0,
    sort: sort,
  );

  @override
  Future<void> report(String commentId, String reason) async {}
}
