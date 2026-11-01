import '../../models/comment_model.dart';
import '../remote/comment_api.dart';
import 'remote_failure.dart';

abstract interface class CommentRepository {
  Future<CommentPage> list(
    CommentTarget target, {
    required int page,
    required int pageSize,
    required String sort,
  });
  Future<MapComment> create(CommentTarget target, String content);
  Future<void> delete(String commentId);
  Future<void> report(String commentId, String reason);
}

class RemoteCommentRepository implements CommentRepository {
  const RemoteCommentRepository(this._api);

  final CommentApi _api;

  @override
  Future<CommentPage> list(
    CommentTarget target, {
    required int page,
    required int pageSize,
    required String sort,
  }) => guardRemoteRequest(
    () => _api.list(target, page: page, pageSize: pageSize, sort: sort),
  );

  @override
  Future<MapComment> create(CommentTarget target, String content) =>
      guardRemoteRequest(() => _api.create(target, content));

  @override
  Future<void> delete(String commentId) =>
      guardRemoteRequest(() => _api.delete(commentId));

  @override
  Future<void> report(String commentId, String reason) =>
      guardRemoteRequest(() => _api.report(commentId, reason));
}
