import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/credibility_screen.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('renders customer credibility view with priority and score bar', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(320, 700);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final customerData = CredibilityModel(
      userId: 'user-c1',
      fullName: 'Nguyen Van A',
      email: 'a@gmail.com',
      userType: 'Customer',
      credibilityScore: 85,
      credibilityStatus: 'Good',
      recentHistories: [],
    );
    final repository = _FakeCredibilityRepo(data: customerData);

    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(repository),
        child: const MaterialApp(home: CredibilityScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Nguyen Van A'), findsOneWidget);
    expect(find.text('Credibility'), findsOneWidget);
    expect(find.text('High priority'), findsOneWidget);
    expect(find.text('Score (0 - 100)'), findsOneWidget);
    expect(find.text('Daily check-in'), findsOneWidget);
    expect(find.text('Check in'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('History'), 300);
    expect(find.text('History'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Restore requests'), 300);
    expect(find.text('Restore requests'), findsOneWidget);
    expect(find.text('Violations'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('renders supporter credibility summary and performance action', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(320, 700);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final supporterData = CredibilityModel(
      userId: 'user-s1',
      fullName: 'Le Thi Supporter',
      email: 'supporter@gmail.com',
      userType: 'Supporter',
      credibilityScore: 92,
      credibilityStatus: 'Good',
      supportPoints: 45,
      tasksDone: 6,
      tasksResolved: 6,
      avgResponseSeconds: 150.0,
      recentHistories: [],
    );
    final repository = _FakeCredibilityRepo(data: supporterData);

    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(repository),
        child: const MaterialApp(home: CredibilityScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Le Thi Supporter'), findsOneWidget);
    expect(find.text('Support Points'), findsOneWidget);
    expect(find.text('Cumulative points · Maximum 100'), findsOneWidget);
    expect(find.text('45 / 100'), findsOneWidget);
    expect(find.text('Assigned'), findsNothing);
    expect(find.text('Completed'), findsNothing);
    expect(find.text('Average response'), findsNothing);
    expect(find.text('Credibility'), findsOneWidget);
    expect(find.text('92 / 100'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Performance'), 300);
    expect(find.text('Performance'), findsOneWidget);
    expect(find.text('Restore requests'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}

class _FakeCredibilityRepo implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) => throw UnimplementedError();

  _FakeCredibilityRepo({required this.data});
  final CredibilityModel data;

  @override
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) async {
    return data;
  }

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
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) async {
    throw UnimplementedError();
  }

  @override
  Future<CredibilityCheckInModel> getCheckInStatus() async =>
      _checkInStatus(data.credibilityScore, data.credibilityStatus);

  @override
  Future<CredibilityCheckInModel> checkIn() async =>
      _checkInStatus(data.credibilityScore, data.credibilityStatus);
}

CredibilityCheckInModel _checkInStatus(int score, String status) =>
    CredibilityCheckInModel(
      serverDate: DateTime.utc(2026, 11, 11),
      checkedInToday: false,
      currentStreak: 0,
      daysUntilReward: 1,
      nextRewardPoints: 1,
      rewardPoints: 0,
      credibilityScore: score,
      credibilityStatus: status,
    );
