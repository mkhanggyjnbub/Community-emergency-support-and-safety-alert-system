import 'dart:async';

import 'package:community_emergency_sos/data/repositories/evidence_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/evidence_draft.dart';
import 'package:community_emergency_sos/models/evidence_model.dart';
import 'package:community_emergency_sos/providers/evidence_provider.dart';
import 'package:community_emergency_sos/providers/connectivity_provider.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  const userId = '018f47a0-7b7c-7000-8000-000000000001';

  test(
    'unlock verifies the PIN and loads evidence through repository',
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

  test('list metadata loads before the PIN is verified', () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());

    await provider.loadList(userId);

    expect(repository.verifiedPin, isNull);
    expect(provider.isUnlocked, isFalse);
    expect(provider.listState, EvidenceLoadState.loaded);
    expect(provider.items, hasLength(1));
  });

  test('save updates provider state without exposing API to the UI', () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());
    await provider.unlock(userId, '123456');

    final saved = await provider.save(
      const EvidenceDraft(title: 'New evidence', localFilePaths: ['photo.jpg']),
    );

    expect(saved.evidenceTitle, 'New evidence');
    expect(provider.items.first.evidenceTitle, 'New evidence');
    expect(provider.listState, EvidenceLoadState.loaded);
  });

  test('an older list request cannot hide newly saved evidence', () async {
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

  test('offline preview can create evidence without an unlocked PIN', () async {
    final repository = _EvidenceRepositoryFake();
    final provider = EvidenceProvider(repository, ConnectivityProvider());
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
  });

  test(
    'change PIN forwards all values and locks the evidence session',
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

  test('change PIN is rejected while offline', () async {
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

  test(
    'response from a previous session cannot populate evidence state',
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
}

class _EvidenceRepositoryFake implements EvidenceRepository {
  String? verifiedPin;
  (String, String, String)? changedPin;
  Completer<List<EvidenceModel>>? getAllCompleter;
  final pendingSync = Completer<int>();

  static EvidenceModel evidence({String title = 'Existing evidence'}) =>
      EvidenceModel(
        evidenceId: '018f47a0-7b7c-7000-8000-000000000010',
        evidenceGroupId: '018f47a0-7b7c-7000-8000-000000000010',
        versionNumber: 1,
        versionStatus: 'ACTIVE',
        sourceType: 'MANUAL',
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
  Future<EvidenceModel> save(String userId, EvidenceDraft draft) async =>
      evidence(title: draft.title).copyWith(syncStatus: 'PENDING');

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
