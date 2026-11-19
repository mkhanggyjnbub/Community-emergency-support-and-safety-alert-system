import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/credibility_task_screen.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('validates short restore request content', (tester) async {
    tester.view.physicalSize = const Size(320, 700);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final repository = _FakeCredibilityRepository();
    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(repository),
        child: MaterialApp(home: CredibilityTaskScreen(history: _history())),
      ),
    );

    await tester.enterText(
      find.byKey(const Key('restore-request-content')),
      'short',
    );
    await tester.tap(find.byKey(const Key('submit-restore-request')));
    await tester.pump();

    expect(
      find.text('The reason must contain at least 10 characters.'),
      findsOneWidget,
    );
    expect(repository.createCallCount, 0);
    expect(tester.takeException(), isNull);
  });
}

CredibilityHistoryModel _history() => CredibilityHistoryModel(
  historyId: 'history-1',
  pointDelta: -10,
  balanceAfter: 70,
  reason: 'Incorrect report',
  createdAt: DateTime.utc(2026, 10, 6),
);

class _FakeCredibilityRepository implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({String? targetUserId}) =>
      throw UnimplementedError();

  int createCallCount = 0;

  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) async {
    createCallCount++;
    return CredibilityRestoreRequestModel(
      restoreRequestId: 'restore-1',
      requesterUserId: 'user-1',
      credibilityHistoryId: credibilityHistoryId,
      requestContent: requestContent,
      status: 'pending',
      createdAt: DateTime.utc(2026, 10, 6),
    );
  }

  @override
  Future<CredibilityCheckInModel> getCheckInStatus() =>
      throw UnimplementedError();

  @override
  Future<CredibilityCheckInModel> checkIn() => throw UnimplementedError();

  @override
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) =>
      throw UnimplementedError();

  @override
  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) => throw UnimplementedError();
}
