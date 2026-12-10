import 'dart:async';

import 'package:community_emergency_sos/data/repositories/evidence_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/evidence_draft.dart';
import 'package:community_emergency_sos/models/evidence_model.dart';
import 'package:community_emergency_sos/providers/evidence_provider.dart';
import 'package:community_emergency_sos/providers/connectivity_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "unlock verifies the PIN and loads evidence through repository": "[UT450-01] UnlockAndLoadEvidenceList_UnlockVerifiesThePINAndLoadsEvidenceThroughRepository_UnlockVerifiesThePINAndLoadsEvidenceThroughRepository",
  "list metadata loads before the PIN is verified": "[UT446-03] LoadList_ListMetadataLoadsBeforeThePINIsVerified_ListMetadataLoadsBeforeThePINIsVerified",
  "UT088-01 save updates list and pending sync state": "[UT088-01] Save_ListAndPendingSyncState_UpdatesListAndPendingSyncState",
  "an older list request cannot hide newly saved evidence": "[UT446-02] LoadList_NewlySavedEvidence_HideNewlySavedEvidence",
  "UT088-03 save allows a new offline draft from cached preview": "[UT447-04] LoadOfflinePreview_ANewOfflineDraftFromCachedPreview_AllowsANewOfflineDraftFromCachedPreview",
  "UT088-02 save rejects editing existing evidence while offline": "[UT447-03] LoadOfflinePreview_EditingExistingEvidenceWhileOffline_RejectsEditingExistingEvidenceWhileOffline",
  "UT088-04 save rejects when no evidence user is available": "[UT088-02] Save_WhenNoEvidenceUserIsAvailable_RejectsWhenNoEvidenceUserIsAvailable",
  "SOS evidence allows metadata edits but rejects attachment changes": "[UT449-01] SaveAndProtectSOSAttachments_MetadataEditsButRejectsAttachmentChanges_AllowsMetadataEditsButRejectsAttachmentChanges",
  "change PIN forwards all values and locks the evidence session": "[UT445-01] ChangePin_ChangePINForwardsAllValuesAndLocksTheEvidenceSession_ChangePINForwardsAllValuesAndLocksTheEvidenceSession",
  "change PIN is rejected while offline": "[UT445-02] ChangePin_ChangePINIsRejectedWhileOffline_ChangePINIsRejectedWhileOffline",
  "forgot PIN verifies OTP and resets through a one-time token": "[UT448-01] RequestPinRecovery_ForgotPINVerifiesOTPAndResetsThroughAOneTimeToken_ForgotPINVerifiesOTPAndResetsThroughAOneTimeToken",
  "UT087-01 bindSession clears state and rejects an old session response": "[UT446-01] LoadList_AnOldSessionResponse_RejectsAnOldSessionResponse",
  "UT087-02 bindSession keeps state for the same bound user": "[UT447-01] LoadOfflinePreview_StateForTheSameBoundUser_KeepsStateForTheSameBoundUser",
  "UT087-03 bindSession with null clears sensitive state": "[UT447-02] LoadOfflinePreview_BindSessionWithNullClearsSensitiveState_UT08703BindSessionWithNullClearsSensitiveState"
};


void main() {
  const userId = '018f47a0-7b7c-7000-8000-000000000001';

  test(
    reportCaseTitle('unlock verifies the PIN and loads evidence through repository', reportTitles),
    () async {
      final repository = _EvidenceRepositoryFake();
      final provider = EvidenceProvider(repository, ConnectivityProvider());

      await provider.unlock(userId, '123456');

      expect(repository.verifiedPin, '123456');
      expect(provider.isUnlocked, isTrue);
      expect(provider.listState, EvidenceLoadState.loaded);
      expect(provider.items, hasLength(1));

      provider.lock();
      expect(provider.isUnlocked, isFalse);
      expect(provider.items, isEmpty);
    },
  );

  test(reportCaseTitle('list metadata loads before the PIN is verified', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());

    await provider.loadList(userId);

    expect(repository.verifiedPin, isNull);
    expect(provider.isUnlocked, isFalse);
    expect(provider.listState, EvidenceLoadState.loaded);
    expect(provider.items, hasLength(1));
  });

  test(reportCaseTitle('UT088-01 save updates list and pending sync state', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());
    await provider.unlock(userId, '123456');

    final saved = await provider.save(
      const EvidenceDraft(title: 'New evidence', localFilePaths: ['photo.jpg']),
    );

    expect(saved.evidenceTitle, 'New evidence');
    expect(provider.items.first.evidenceTitle, 'New evidence');
    expect(provider.listState, EvidenceLoadState.loaded);
    expect(provider.syncState, EvidenceSyncState.pending);
    expect(repository.saveCalls, 1);
  });

  test(reportCaseTitle('an older list request cannot hide newly saved evidence', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final delayedList = Completer<List<EvidenceModel>>();
    repository.getAllCompleter = delayedList;
    final provider = EvidenceProvider(repository, ConnectivityProvider());
    final loading = provider.loadList(userId);
    await Future<void>.delayed(Duration.zero);

    await provider.save(
      const EvidenceDraft(title: 'Keep me', localFilePaths: ['photo.jpg']),
    );
    delayedList.complete(const []);
    await loading;

    expect(provider.items, hasLength(1));
    expect(provider.items.single.evidenceTitle, 'Keep me');
  });

  test(
    reportCaseTitle('UT088-03 save allows a new offline draft from cached preview', reportTitles),
    () async {
      final repository = _EvidenceRepositoryFake();
      final connectivity = ConnectivityProvider()..isOnline = false;
      final provider = EvidenceProvider(repository, connectivity);
      await provider.loadOfflinePreview(userId);

      final saved = await provider.save(
        const EvidenceDraft(
          title: 'Offline evidence',
          localFilePaths: ['photo.jpg'],
        ),
      );

      expect(saved.evidenceTitle, 'Offline evidence');
      expect(provider.isUnlocked, isFalse);
      expect(provider.items.first.evidenceTitle, 'Offline evidence');
    },
  );

  test(
    reportCaseTitle('UT088-02 save rejects editing existing evidence while offline', reportTitles),
    () async {
      final repository = _EvidenceRepositoryFake();
      final connectivity = ConnectivityProvider()..isOnline = false;
      final provider = EvidenceProvider(repository, connectivity);
      await provider.loadOfflinePreview(userId);

      await expectLater(
        provider.save(
          EvidenceDraft(
            title: 'Edited evidence',
            initial: _EvidenceRepositoryFake.evidence(),
          ),
        ),
        throwsA(
          isA<AppFailure>()
              .having((failure) => failure.kind, 'kind', FailureKind.network)
              .having(
                (failure) => failure.message,
                'message',
                'Reconnect before editing existing evidence.',
              ),
        ),
      );

      expect(repository.saveCalls, 0);
    },
  );

  test(reportCaseTitle('UT088-04 save rejects when no evidence user is available', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());

    await expectLater(
      provider.save(const EvidenceDraft(title: 'No owner')),
      throwsA(
        isA<StateError>().having(
          (error) => error.message,
          'message',
          'Evidence user is unavailable.',
        ),
      ),
    );

    expect(repository.saveCalls, 0);
  });

  test(
    reportCaseTitle('SOS evidence allows metadata edits but rejects attachment changes', reportTitles),
    () async {
      final repository = _EvidenceRepositoryFake();
      final provider = EvidenceProvider(repository, ConnectivityProvider());
      await provider.unlock(userId, '123456');
      final initial = _EvidenceRepositoryFake.evidence(sourceType: 'SOS');

      await provider.save(
        EvidenceDraft(
          title: 'Updated SOS title',
          description: 'Updated SOS content',
          retainedAttachments: initial.attachments,
          initial: initial,
        ),
      );

      await expectLater(
        provider.save(
          EvidenceDraft(
            title: 'Remove SOS file',
            retainedAttachments: const [],
            initial: initial,
          ),
        ),
        throwsA(
          isA<AppFailure>()
              .having((failure) => failure.kind, 'kind', FailureKind.validation)
              .having(
                (failure) => failure.message,
                'message',
                'Files captured for SOS evidence cannot be changed or removed.',
              ),
        ),
      );

      expect(repository.saveCalls, 1);
    },
  );

  test(
    reportCaseTitle('change PIN forwards all values and locks the evidence session', reportTitles),
    () async {
      final repository = _EvidenceRepositoryFake();
      final provider = EvidenceProvider(repository, ConnectivityProvider());
      await provider.unlock(userId, '123456');

      await provider.changePin(userId, '123456', '654321', '654321');

      expect(repository.changedPin, ('123456', '654321', '654321'));
      expect(provider.isUnlocked, isFalse);
      expect(provider.items, isEmpty);
    },
  );

  test(reportCaseTitle('change PIN is rejected while offline', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final connectivity = ConnectivityProvider()..isOnline = false;
    final provider = EvidenceProvider(repository, connectivity);

    await expectLater(
      provider.changePin(userId, '123456', '654321', '654321'),
      throwsA(
        isA<AppFailure>().having(
          (failure) => failure.kind,
          'kind',
          FailureKind.network,
        ),
      ),
    );

    expect(repository.changedPin, isNull);
  });

  test(reportCaseTitle('forgot PIN verifies OTP and resets through a one-time token', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());

    final expiresIn = await provider.requestPinRecovery(userId);
    final recoveryToken = await provider.verifyPinRecoveryOtp(userId, '123456');
    await provider.resetPin(userId, recoveryToken, '654321', '654321');

    expect(expiresIn, 60);
    expect(repository.verifiedRecoveryOtp, '123456');
    expect(repository.resetPinValues, ('recovery-token', '654321', '654321'));
    expect(provider.accessStatus?.hasPin, isTrue);
    expect(provider.isUnlocked, isFalse);
  });

  test(
    reportCaseTitle('UT087-01 bindSession clears state and rejects an old session response', reportTitles),
    () async {
      const secondUserId = '018f47a0-7b7c-7000-8000-000000000002';
      final repository = _EvidenceRepositoryFake();
      final delayedList = Completer<List<EvidenceModel>>();
      repository.getAllCompleter = delayedList;
      final provider = EvidenceProvider(repository, ConnectivityProvider());
      provider.bindSession(userId);

      final loading = provider.loadList(userId);
      await Future<void>.delayed(Duration.zero);
      provider.bindSession(secondUserId);
      delayedList.complete([_EvidenceRepositoryFake.evidence()]);
      await loading;

      expect(provider.items, isEmpty);
      expect(provider.isUnlocked, isFalse);
      provider.dispose();
    },
  );

  test(reportCaseTitle('UT087-02 bindSession keeps state for the same bound user', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());
    provider.bindSession(userId);
    await provider.loadOfflinePreview(userId);

    provider.bindSession(userId);

    expect(provider.items, hasLength(1));
    expect(provider.listState, EvidenceLoadState.loaded);
  });

  test(reportCaseTitle('UT087-03 bindSession with null clears sensitive state', reportTitles), () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());
    provider.bindSession(userId);
    await provider.loadOfflinePreview(userId);

    provider.bindSession(null);

    expect(provider.items, isEmpty);
    expect(provider.isUnlocked, isFalse);
    expect(provider.listState, EvidenceLoadState.idle);
    expect(provider.syncState, EvidenceSyncState.idle);
  });
}

class _EvidenceRepositoryFake implements EvidenceRepository {
  String? verifiedPin;
  (String, String, String)? changedPin;
  String? verifiedRecoveryOtp;
  (String, String, String)? resetPinValues;
  int saveCalls = 0;
  Completer<List<EvidenceModel>>? getAllCompleter;
  final pendingSync = Completer<int>();

  static EvidenceModel evidence({
    String title = 'Existing evidence',
    String sourceType = 'MANUAL',
  }) => EvidenceModel(
    evidenceId: '018f47a0-7b7c-7000-8000-000000000010',
    evidenceGroupId: '018f47a0-7b7c-7000-8000-000000000010',
    versionNumber: 1,
    versionStatus: 'ACTIVE',
    sourceType: sourceType,
    evidenceTitle: title,
    attachments: [
      EvidenceAttachmentModel(
        evidenceAttachmentId: '018f47a0-7b7c-7000-8000-000000000011',
        mediaType: 'image',
        fileUrl: 'https://example.test/file.jpg',
        fileSizeBytes: 10,
        sortOrder: 1,
        createdAt: DateTime.utc(2026),
      ),
    ],
    createdAt: DateTime.utc(2026),
  );

  @override
  Future<EvidenceAccessStatus> createPin(
    String userId,
    String pin,
    String confirmation,
  ) async => const EvidenceAccessStatus(isEnabled: true, hasPin: true);

  @override
  Future<void> changePin(
    String userId,
    String currentPin,
    String newPin,
    String confirmation,
  ) async {
    changedPin = (currentPin, newPin, confirmation);
  }

  @override
  Future<int> requestPinRecovery(String userId) async => 60;

  @override
  Future<String> verifyPinRecoveryOtp(String userId, String otp) async {
    verifiedRecoveryOtp = otp;
    return 'recovery-token';
  }

  @override
  Future<EvidenceAccessStatus> resetPin(
    String userId,
    String recoveryToken,
    String newPin,
    String confirmation,
  ) async {
    resetPinValues = (recoveryToken, newPin, confirmation);
    return const EvidenceAccessStatus(isEnabled: true, hasPin: true);
  }

  @override
  Future<void> delete(String userId, String groupId, String pin) async {}

  @override
  Future<void> discardLocal(String userId, String localEvidenceId) async {}

  @override
  Future<List<int>> downloadFile(String fileUrl, String pin) async => [1];

  @override
  Future<EvidenceAccessStatus> getAccess(String userId) async =>
      const EvidenceAccessStatus(isEnabled: true, hasPin: true);

  @override
  Future<List<EvidenceModel>> getAll(String userId) async =>
      getAllCompleter?.future ?? [evidence()];

  @override
  Future<List<EvidenceModel>> getCached(String userId) async => [evidence()];

  @override
  Future<EvidenceDetailModel> getDetail(
    String userId,
    String groupId,
    String pin,
  ) async => EvidenceDetailModel(
    activeVersion: evidence(),
    versionHistory: [evidence()],
  );

  @override
  Future<EvidenceModel> save(String userId, EvidenceDraft draft) async {
    saveCalls++;
    return evidence(title: draft.title).copyWith(syncStatus: 'PENDING');
  }

  @override
  Future<int> synchronizePending(
    String userId,
    String pin, {
    bool force = false,
    FutureOr<void> Function()? onProgress,
  }) => pendingSync.future;

  @override
  Future<void> setAccess(String userId, bool enabled, {String? pin}) async {}

  @override
  Future<void> verifyPin(String userId, String pin) async {
    verifiedPin = pin;
  }
}
