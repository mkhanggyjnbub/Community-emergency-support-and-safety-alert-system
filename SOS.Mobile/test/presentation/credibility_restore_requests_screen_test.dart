import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/data/repositories/supporter_performance_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/models/supporter_performance_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/credibility_restore_requests_screen.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:community_emergency_sos/providers/supporter_performance_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('customer sees credibility restore request states', (
    tester,
  ) async {
    _useNarrowPhone(tester);
    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(_RestoreCredibilityRepository()),
        child: const MaterialApp(
          home: CredibilityRestoreRequestsScreen(includeSupportPoints: false),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Restore requests'), findsOneWidget);
    expect(find.text('Pending review'), findsOneWidget);
    expect(find.text('Restored +5'), findsOneWidget);
    expect(find.text('Request restoration'), findsOneWidget);
    expect(find.text('Support points'), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets('supporter sees Support Point request states', (tester) async {
    _useNarrowPhone(tester);
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(
            create: (_) => CredibilityProvider(_RestoreCredibilityRepository()),
          ),
          ChangeNotifierProvider(
            create: (_) => SupporterPerformanceProvider(
              _RestoreSupporterPerformanceRepository(),
            ),
          ),
        ],
        child: const MaterialApp(
          home: CredibilityRestoreRequestsScreen(includeSupportPoints: true),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Support points'), findsOneWidget);
    await tester.tap(find.text('Support points'));
    await tester.pumpAndSettle();

    expect(find.text('Pending review'), findsOneWidget);
    expect(find.text('Restored'), findsOneWidget);
    expect(find.text('Request restoration'), findsNothing);
    expect(tester.takeException(), isNull);
  });
}

void _useNarrowPhone(WidgetTester tester) {
  tester.view.physicalSize = const Size(320, 700);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.resetPhysicalSize);
  addTearDown(tester.view.resetDevicePixelRatio);
}

class _RestoreCredibilityRepository implements CredibilityRepository {
  @override
  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async => CredibilityHistoryPageModel(
    items: [
      _credibilityHistory('pending', -3),
      _credibilityHistory('approved', -5, restoredPoints: 5),
      _credibilityHistory(null, -2),
    ],
    pageNumber: pageNumber,
    totalPages: 1,
    totalItems: 3,
  );

  @override
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) =>
      throw UnimplementedError();

  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) => throw UnimplementedError();

  @override
  Future<CredibilityCheckInModel> getCheckInStatus() =>
      throw UnimplementedError();

  @override
  Future<CredibilityCheckInModel> checkIn() => throw UnimplementedError();
}

class _RestoreSupporterPerformanceRepository
    implements SupporterPerformanceRepository {
  @override
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) async => SupportPointHistoryPageModel(
    items: [_supportHistory('pending', -3), _supportHistory('approved', -4)],
    pageNumber: pageNumber,
    totalPages: 1,
    totalItems: 2,
  );

  @override
  Future<SupporterPerformanceModel> getPerformance() =>
      throw UnimplementedError();

  @override
  Future<void> requestRestore(String historyId, String content) =>
      throw UnimplementedError();
}

CredibilityHistoryModel _credibilityHistory(
  String? status,
  int delta, {
  int? restoredPoints,
}) => CredibilityHistoryModel(
  historyId: 'credibility-$status-$delta',
  pointDelta: delta,
  balanceAfter: 80,
  reason: 'Credibility deduction',
  createdAt: DateTime.utc(2026, 11, 12),
  restoreRequestStatus: status,
  restoredPoints: restoredPoints,
);

SupportPointHistoryModel _supportHistory(String status, int delta) =>
    SupportPointHistoryModel(
      id: 'support-$status-$delta',
      pointDelta: delta,
      balanceAfter: 30,
      reason: 'Support Point deduction',
      createdAt: DateTime.utc(2026, 11, 12),
      restoreRequestStatus: status,
    );
