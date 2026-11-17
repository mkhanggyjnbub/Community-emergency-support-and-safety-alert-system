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
      expect(provider.commentCooldownSeconds, inInclusiveRange(2, 3));
      expect(repository.createCalls, 1);

      provider.dispose();
    },
  );

  test(
    'hidden comment is acknowledged without entering the public list',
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

  test(
    'moderation unavailable keeps draft retryable without cooldown',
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
    expect(provider.errorMessage, contains('23 seconds'));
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
    expect(
      provider.errorMessage,
      contains('Please edit it before trying again.'),
    );
    expect(provider.isCommentCooldownActive, isFalse);

    provider.dispose();
  });

  test('429 uses singular English wording for one second', () async {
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
