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
    expect(find.text('Restricted'), findsOneWidget);
    expect(find.text('Create comments'), findsOneWidget);
    expect(find.text('Review required'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}

class _AccessRepository implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) async => const CredibilityAccessStatusModel(
    score: 35,
    level: 'Restricted',
    requiredScoreForFullAccess: 50,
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
        accessMode: 'RequireReview',
        isAllowed: true,
        requiredScore: 0,
        message: 'Your report will be reviewed before publication.',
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
