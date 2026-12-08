import 'dart:async';

import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import '../unit_case_titles.dart';

const reportTitles = {
  "CredibilityProvider.submitRestoreRequest trims content and exposes the created request": "[UT440-03] SubmitRestoreRequest_TheCreatedRequest_ExposesTheCreatedRequest",
  "CredibilityProvider.submitRestoreRequest prevents a duplicate submission while the first is running": "[UT440-02] SubmitRestoreRequest_CredibilityProviderSubmitRestoreRequestPreventsADuplicateSubmissionWhileTheFir_CredibilityProviderSubmitRestoreRequestPreventsADuplicateSubmissionWhileTheFirstIs",
  "CredibilityProvider.submitRestoreRequest exposes repository failure message": "[UT440-01] SubmitRestoreRequest_RepositoryFailureMessage_ExposesRepositoryFailureMessage",
  "CredibilityProvider request lifecycle loads access status and exposes feature decisions": "[UT438-01] FetchAccessStatus_FeatureDecisions_ExposesFeatureDecisions",
  "CredibilityProvider request lifecycle ignores an older history response": "[UT439-02] FetchCredibilityHistory_CredibilityProviderRequestLifecycleIgnoresAnOlderHistoryResponse_CredibilityProviderRequestLifecycleIgnoresAnOlderHistoryResponse",
  "CredibilityProvider request lifecycle does not notify after disposal": "[UT439-01] FetchCredibilityHistory_CredibilityProviderRequestLifecycleDoesNotNotifyAfterDisposal_CredibilityProviderRequestLifecycleDoesNotNotifyAfterDisposal"
};


void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  group('CredibilityProvider.submitRestoreRequest', () {
    test(reportCaseTitle('trims content and exposes the created request', reportTitles), () async {
      final repository = _FakeCredibilityRepository();
      final provider = CredibilityProvider(repository);

      final created = await provider.submitRestoreRequest(
        credibilityHistoryId: 'history-1',
        requestContent: '  Please review this deduction.  ',
      );

      expect(created, isTrue);
      expect(repository.lastContent, 'Please review this deduction.');
      expect(provider.lastRestoreRequest?.status, 'pending');
      expect(provider.restoreErrorMessage, isNull);
      expect(provider.isSubmittingRestore, isFalse);
    });

    test(
      reportCaseTitle('prevents a duplicate submission while the first is running', reportTitles),
      () async {
        final completer = Completer<CredibilityRestoreRequestModel>();
        final repository = _FakeCredibilityRepository(completer: completer);
        final provider = CredibilityProvider(repository);

        final first = provider.submitRestoreRequest(
          credibilityHistoryId: 'history-1',
          requestContent: 'Please review this deduction.',
        );
        final second = await provider.submitRestoreRequest(
          credibilityHistoryId: 'history-1',
          requestContent: 'Please review this deduction.',
        );

        expect(second, isFalse);
        expect(repository.createCallCount, 1);

        completer.complete(_request());
        expect(await first, isTrue);
      },
    );

    test(reportCaseTitle('exposes repository failure message', reportTitles), () async {
      final repository = _FakeCredibilityRepository(
        failure: const AppFailure(
          FailureKind.conflict,
          'A restore request is already pending.',
        ),
      );
      final provider = CredibilityProvider(repository);

      final created = await provider.submitRestoreRequest(
        credibilityHistoryId: 'history-1',
        requestContent: 'Please review this deduction.',
      );

      expect(created, isFalse);
      expect(
        provider.restoreErrorMessage,
        'A restore request is already pending.',
      );
    });
  });

  group('CredibilityProvider request lifecycle', () {
    test(reportCaseTitle('loads access status and exposes feature decisions', reportTitles), () async {
      final provider = CredibilityProvider(_AccessCredibilityRepository());

      await provider.fetchAccessStatus();

      expect(provider.accessStatus?.score, 35);
      expect(provider.accessStatus?.level, 'Restricted');
      expect(provider.accessFor('COMMENT_CREATE')?.isAllowed, isFalse);
      expect(provider.isAccessLoading, isFalse);
      expect(provider.accessErrorMessage, isNull);
    });

    test(reportCaseTitle('ignores an older history response', reportTitles), () async {
      final repository = _DeferredCredibilityRepository();
      final provider = CredibilityProvider(repository);

      final first = provider.fetchCredibilityHistory(pageNumber: 1);
      final second = provider.fetchCredibilityHistory(pageNumber: 2);
      repository.completeHistory(2);
      await second;
      repository.completeHistory(1);
      await first;

      expect(provider.historyPageNumber, 2);
      expect(provider.historyItems.single.reason, 'Page 2');
    });

    test(reportCaseTitle('does not notify after disposal', reportTitles), () async {
      final repository = _DeferredCredibilityRepository();
      final provider = CredibilityProvider(repository);
      final request = provider.fetchCredibilityHistory();

      provider.dispose();
      repository.completeHistory(1);

      await request;
    });
  });
}

class _AccessCredibilityRepository implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) async => const CredibilityAccessStatusModel(
    score: 35,
    level: 'Restricted',
    requiredScoreForFullAccess: 90,
    features: [
      CredibilityFeatureAccessModel(
        featureCode: 'COMMENT_CREATE',
        accessMode: 'Deny',
        isAllowed: false,
        requiredScore: 50,
        message: 'This feature requires a credibility score of at least 50.',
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
  Future<CredibilityCheckInModel> getCheckInStatus() =>
      throw UnimplementedError();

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

CredibilityRestoreRequestModel _request() => CredibilityRestoreRequestModel(
  restoreRequestId: 'restore-1',
  requesterUserId: 'user-1',
  credibilityHistoryId: 'history-1',
  requestContent: 'Please review this deduction.',
  status: 'pending',
  createdAt: DateTime.utc(2026, 10, 6),
);

class _FakeCredibilityRepository implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) => throw UnimplementedError();

  _FakeCredibilityRepository({this.completer, this.failure});

  final Completer<CredibilityRestoreRequestModel>? completer;
  final AppFailure? failure;
  int createCallCount = 0;
  String? lastContent;

  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) {
    createCallCount++;
    lastContent = requestContent;
    if (failure != null) throw failure!;
    return completer?.future ?? Future.value(_request());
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

class _DeferredCredibilityRepository implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) => throw UnimplementedError();

  final Map<int, Completer<CredibilityHistoryPageModel>> _historyRequests = {};

  void completeHistory(int pageNumber) {
    _historyRequests[pageNumber]!.complete(
      CredibilityHistoryPageModel(
        items: [
          CredibilityHistoryModel(
            historyId: 'history-$pageNumber',
            pointDelta: 1,
            balanceAfter: 80,
            reason: 'Page $pageNumber',
            createdAt: DateTime(2026),
          ),
        ],
        pageNumber: pageNumber,
        totalPages: 3,
        totalItems: 21,
      ),
    );
  }

  @override
  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) {
    return (_historyRequests[pageNumber] ??=
            Completer<CredibilityHistoryPageModel>())
        .future;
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
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) => throw UnimplementedError();
}
