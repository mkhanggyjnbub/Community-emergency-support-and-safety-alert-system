import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/credibility_screen.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('renders customer credibility view with priority and score bar', (
    tester,
  ) async {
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
    expect(find.text('Credibility score (0 - 100)'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Point History'), 200);
    expect(find.text('Point History'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Violation Behaviors'), 200);
    expect(find.text('Violation Behaviors'), findsOneWidget);
  });

  testWidgets('renders supporter credibility summary and performance action', (
    tester,
  ) async {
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
    expect(find.text('Cumulative points · No maximum'), findsOneWidget);
    expect(find.text('45'), findsOneWidget);
    expect(find.text('Assigned'), findsNothing);
    expect(find.text('Completed'), findsNothing);
    expect(find.text('Average response'), findsNothing);
    expect(find.text('Overall Credibility Score'), findsOneWidget);
    expect(find.text('92 / 100'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Supporter Performance'), 200);
    expect(find.text('Supporter Performance'), findsOneWidget);
  });
}

class _FakeCredibilityRepo implements CredibilityRepository {
  _FakeCredibilityRepo({required this.data});
  final CredibilityModel data;

  @override
  Future<CredibilityCheckInModel> getCheckInStatus() async =>
      CredibilityCheckInModel(
        serverDate: DateTime.utc(2026, 10, 6),
        checkedInToday: false,
        currentStreak: 0,
        daysUntilReward: 7,
        nextRewardPoints: 8,
        rewardPoints: 0,
        credibilityScore: data.credibilityScore,
        credibilityStatus: data.credibilityStatus,
      );

  @override
  Future<CredibilityCheckInModel> checkIn() => throw UnimplementedError();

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
}
