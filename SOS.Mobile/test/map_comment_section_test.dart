import 'package:community_emergency_sos/data/repositories/comment_repository.dart';
import 'package:community_emergency_sos/models/comment_model.dart';
import 'package:community_emergency_sos/presentation/widgets/map_comment_section.dart';
import 'package:community_emergency_sos/providers/comment_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

void main() {
  // Chức năng: xem bình luận trên bản đồ. Arrange: widget có provider và repository rỗng.
  // Act: dựng widget rồi hoàn tất frame đầu. Assert: mở đúng đối tượng một lần, không lỗi và sẵn sàng hiển thị.
  testWidgets('[UT107-32] ViewComments_InitialWidgetBuild_LoadsTargetOnceWithoutError', (tester) async {
    final repository = _CommentRepository();
    final provider = CommentProvider(repository);
    addTearDown(provider.dispose);

    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: const MaterialApp(
          home: Scaffold(
            body: MapCommentSection(targetType: 'incident', targetId: '1'),
          ),
        ),
      ),
    );
    await tester.pump();

    expect(tester.takeException(), isNull);
    expect(repository.listCalls, 1);
    expect(provider.target?.key, 'incident:1');
    expect(provider.state, CommentLoadState.ready);
  });
}

class _CommentRepository implements CommentRepository {
  int listCalls = 0;

  @override
  Future<CommentPage> list(
    CommentTarget target, {
    required int page,
    required int pageSize,
    required String sort,
  }) async {
    listCalls++;
    return CommentPage(
      items: const [],
      totalCount: 0,
      page: page,
      pageSize: pageSize,
      totalPages: 0,
      sort: sort,
    );
  }

  @override
  Future<MapComment> create(CommentTarget target, String content) =>
      throw UnimplementedError();

  @override
  Future<void> delete(String commentId) => throw UnimplementedError();

  @override
  Future<void> report(String commentId, String reason) =>
      throw UnimplementedError();
}
