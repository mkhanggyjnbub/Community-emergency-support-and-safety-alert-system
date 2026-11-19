import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/data/repositories/supporter_performance_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/models/supporter_performance_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/credibility_restore_requests_screen.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:community_emergency_sos/providers/supporter_performance_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('customer sees credibility restore request states', (
    tester,
  ) async {
    _useNarrowPhone(tester);
    final repository = _RestoreCredibilityRepository();
    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(repository),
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
    expect(find.text('Page 1 / 2'), findsOneWidget);
    expect(repository.pageSizes, [10]);

    await tester.tap(find.byKey(const Key('credibility-restore-next')));
    await tester.pumpAndSettle();

    expect(find.text('Page 2 / 2'), findsOneWidget);
    expect(repository.pages, [1, 2]);
    expect(tester.takeException(), isNull);
  });

  testWidgets('supporter sees Support Point request states', (tester) async {
    _useNarrowPhone(tester);
    final supporterRepository = _RestoreSupporterPerformanceRepository();
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(
            create: (_) => CredibilityProvider(_RestoreCredibilityRepository()),
          ),
          ChangeNotifierProvider(
            create: (_) => SupporterPerformanceProvider(supporterRepository),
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
    expect(find.text('Page 1 / 2'), findsOneWidget);
    expect(supporterRepository.pageSizes, [10]);

    await tester.tap(find.byKey(const Key('support-point-restore-next')));
    await tester.pumpAndSettle();

    expect(find.text('Page 2 / 2'), findsOneWidget);
    expect(supporterRepository.pages, [1, 2]);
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
  Future<CredibilityAccessStatusModel> getAccessStatus({String? targetUserId}) =>
      throw UnimplementedError();

  final List<int> pages = [];
  final List<int> pageSizes = [];

  @override
  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async {
    pages.add(pageNumber);
    pageSizes.add(pageSize);
    return CredibilityHistoryPageModel(
      items: [
        _credibilityHistory('pending', -3),
        _credibilityHistory('approved', -5, restoredPoints: 5),
        _credibilityHistory(null, -2),
      ],
      pageNumber: pageNumber,
      totalPages: 2,
      totalItems: 13,
    );
  }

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
  final List<int> pages = [];
  final List<int> pageSizes = [];

  @override
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) async {
    pages.add(pageNumber);
    pageSizes.add(pageSize);
    return SupportPointHistoryPageModel(
      items: [_supportHistory('pending', -3), _supportHistory('approved', -4)],
      pageNumber: pageNumber,
      totalPages: 2,
      totalItems: 12,
    );
  }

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
