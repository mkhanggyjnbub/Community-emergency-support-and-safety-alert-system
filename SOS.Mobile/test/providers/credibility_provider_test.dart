import 'dart:async';

import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('CredibilityProvider.submitRestoreRequest', () {
    test('trims content and exposes the created request', () async {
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
      'prevents a duplicate submission while the first is running',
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

    test('exposes repository failure message', () async {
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
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) =>
      throw UnimplementedError();

  @override
  Future<List<CredibilityHistoryModel>> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) => throw UnimplementedError();
}
