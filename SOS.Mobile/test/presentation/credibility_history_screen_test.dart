import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/credibility_history_screen.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('disables next page when credibility history is empty', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(320, 700);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(_EmptyCredibilityRepository()),
        child: const MaterialApp(home: CredibilityHistoryScreen()),
      ),
    );
    await tester.pumpAndSettle();

    final nextButton = tester.widget<IconButton>(
      find.widgetWithIcon(IconButton, Icons.chevron_right),
    );
    expect(nextButton.onPressed, isNull);
    expect(find.text('Page 1 / 1'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}

class _EmptyCredibilityRepository implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({String? targetUserId}) =>
      throw UnimplementedError();

  @override
  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async => CredibilityHistoryPageModel(
    items: const [],
    pageNumber: pageNumber,
    totalPages: 1,
    totalItems: 0,
  );

  @override
  Future<CredibilityCheckInModel> getCheckInStatus() =>
      throw UnimplementedError();

  @override
  Future<CredibilityCheckInModel> checkIn() => throw UnimplementedError();

  @override
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) =>
      throw UnimplementedError();

  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) => throw UnimplementedError();
}
