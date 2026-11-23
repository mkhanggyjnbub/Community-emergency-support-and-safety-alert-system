import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/credibility_access_screen.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('access status remains readable on a narrow large-text screen', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(280, 760);
    tester.view.devicePixelRatio = 1;
    tester.platformDispatcher.textScaleFactorTestValue = 1.4;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(_AccessRepository()),
        child: const MaterialApp(home: CredibilityAccessScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Access status'), findsOneWidget);
    expect(find.text('Restricted'), findsWidgets);
    await tester.scrollUntilVisible(
      find.text('Limited + review'),
      300,
      scrollable: find.byType(Scrollable).last,
    );
    expect(find.text('Limited + review'), findsOneWidget);
    expect(find.text('Used 1; 2 remaining of 3.'), findsOneWidget);
    expect(
      find.text('Pending moderator review before publication.'),
      findsOneWidget,
    );
    await tester.scrollUntilVisible(
      find.text('Create comments'),
      300,
      scrollable: find.byType(Scrollable).last,
    );
    expect(find.text('Create comments'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('full access collapses repetitive available feature cards', (
    tester,
  ) async {
    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(_AccessRepository(full: true)),
        child: const MaterialApp(home: CredibilityAccessScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(
      find.byKey(const ValueKey('credibility-access-score-bar')),
      findsOneWidget,
    );
    await tester.scrollUntilVisible(
      find.text('All feature actions are available'),
      300,
      scrollable: find.byType(Scrollable).last,
    );
    expect(
      find.text('1-point buffer before restrictions may apply'),
      findsOneWidget,
    );
    expect(find.text('All feature actions are available'), findsOneWidget);
    expect(find.text('Create comments'), findsNothing);
    expect(find.text('Always available for safety'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}

class _AccessRepository implements CredibilityRepository {
  _AccessRepository({this.full = false});

  final bool full;

  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) async => full
      ? const CredibilityAccessStatusModel(
          score: 91,
          level: 'Excellent',
          requiredScoreForFullAccess: 90,
          features: [
            CredibilityFeatureAccessModel(
              featureCode: 'COMMENT_CREATE',
              accessMode: 'ALLOW',
              isAllowed: true,
              requiredScore: 0,
              message: 'This feature is available.',
            ),
            CredibilityFeatureAccessModel(
              featureCode: 'RESCUE_ACCEPT',
              accessMode: 'ALLOW',
              isAllowed: true,
              requiredScore: 0,
              message: 'This feature is available.',
            ),
          ],
        )
      : const CredibilityAccessStatusModel(
          score: 35,
          level: 'Restricted',
          requiredScoreForFullAccess: 90,
          features: [
            CredibilityFeatureAccessModel(
              featureCode: 'COMMENT_CREATE',
              accessMode: 'Deny',
              isAllowed: false,
              requiredScore: 50,
              message: '',
            ),
            CredibilityFeatureAccessModel(
              featureCode: 'REPORT_CREATE',
              accessMode: 'LIMIT_REVIEW',
              isAllowed: true,
              requiredScore: 0,
              message: 'Your report will be reviewed before publication.',
              maxUsage: 3,
              windowMinutes: 60,
              remainingUsage: 2,
              requiresReview: true,
            ),
          ],
        );

  @override
  Future<CredibilityCheckInModel> checkIn() => throw UnimplementedError();

  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) => throw UnimplementedError();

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

  @override
  Future<CredibilityCheckInModel> getCheckInStatus() =>
      throw UnimplementedError();
}
