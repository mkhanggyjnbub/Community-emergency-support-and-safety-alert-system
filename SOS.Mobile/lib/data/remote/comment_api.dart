import '../../models/comment_model.dart';
import 'api_client.dart';

class CommentApi {
  const CommentApi(this._client);

  final ApiClient _client;

  Future<CommentPage> list(
    CommentTarget target, {
    required int page,
    required int pageSize,
    required String sort,
  }) async {
    final query = Uri(
      queryParameters: {
        'targetType': target.type,
        'targetId': target.id,
        'page': '$page',
        'pageSize': '$pageSize',
        'sort': sort,
      },
    ).query;
    final response = await _client.get('/comments?$query');
    return CommentPage.fromJson(Map<String, dynamic>.from(response as Map));
  }

  Future<MapComment> create(CommentTarget target, String content) async {
    final response = await _client.post(
      '/comments',
      body: {'targetType': target.type, 'targetId': target.id, 'content': content},
    );
    return MapComment.fromJson(Map<String, dynamic>.from(response as Map));
  }

  Future<void> delete(String commentId) =>
      _client.delete('/comments/${Uri.encodeComponent(commentId)}');

  Future<void> report(String commentId, String reason) => _client.post(
    '/comments/${Uri.encodeComponent(commentId)}/reports',
    body: {'reason': reason},
  );
}
