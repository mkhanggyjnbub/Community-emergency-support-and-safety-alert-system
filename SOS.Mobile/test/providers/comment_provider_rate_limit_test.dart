import 'package:flutter_test/flutter_test.dart';

import 'package:community_emergency_sos/data/repositories/comment_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/comment_model.dart';
import 'package:community_emergency_sos/providers/comment_provider.dart';

void main() {
  const target = CommentTarget('checkpoint', 'target-1');

  test(
    'successful comment starts cooldown after backend confirmation',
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

  test('429 uses server retry delay and blocks duplicate taps', () async {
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
    expect(provider.errorMessage, contains('23 giây'));
    expect(await provider.create('Keep this draft'), isFalse);
    expect(repository.createCalls, 1);

    provider.dispose();
  });

  test('duplicate response exposes an editable friendly error', () async {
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
    expect(provider.errorMessage, contains('không gửi nội dung trùng lặp'));
    expect(provider.isCommentCooldownActive, isFalse);

    provider.dispose();
  });
}

class _CommentRepository implements CommentRepository {
  _CommentRepository({this.createError});

  final Object? createError;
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
