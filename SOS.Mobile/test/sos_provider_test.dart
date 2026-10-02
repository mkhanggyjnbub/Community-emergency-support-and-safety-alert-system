import 'package:community_emergency_sos/data/repositories/location_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_evidence_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/device_location.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
<<<<<<< HEAD
=======
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:community_emergency_sos/services/sos_evidence_recorder.dart';
>>>>>>> origin/develop
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('does not create SOS before countdown finishes', (tester) async {
    final repository = _FakeSosRepository(sosMessage: 'Please help me now');
<<<<<<< HEAD
    final provider = SosProvider(repository, _FakeLocationRepository());
=======
    final provider = SosProvider(repository, _FakeLocationService());
>>>>>>> origin/develop

    final trigger = provider.startTrigger(shortcut: 'Medical');
    await tester.pump(const Duration(seconds: 4));
    expect(repository.requests, isEmpty);
    expect(provider.triggerState, SosTriggerState.countingDown);

    await tester.pump(const Duration(seconds: 1));
    await trigger;
    expect(repository.requests, hasLength(1));
    expect(repository.requests.single.ownerUserId, 'user-1');
    expect(repository.requests.single.messageSnapshot, 'Please help me now');
    expect(repository.requests.single.settingsSnapshot['shortcut'], 'Medical');
    expect(provider.triggerState, SosTriggerState.saved);
    provider.dispose();
  });

  testWidgets('cancelling countdown discards the SOS attempt', (tester) async {
    final repository = _FakeSosRepository();
<<<<<<< HEAD
    final provider = SosProvider(repository, _FakeLocationRepository());
=======
    final provider = SosProvider(repository, _FakeLocationService());
>>>>>>> origin/develop

    final trigger = provider.startTrigger();
    await tester.pump(const Duration(seconds: 1));
    provider.cancelCountdown();
    await tester.pump(const Duration(seconds: 5));
    await trigger;
    expect(repository.requests, isEmpty);
    expect(provider.triggerState, SosTriggerState.idle);
    provider.dispose();
  });

  testWidgets('records, closes SOS locally, and saves evidence on stop', (
    tester,
  ) async {
    final repository = _FakeSosRepository(autoRecordEvidence: true);
    final recorder = _FakeSosEvidenceRecorder();
    final provider = SosProvider(
      repository,
<<<<<<< HEAD
      _FakeLocationRepository(),
=======
      _FakeLocationService(),
>>>>>>> origin/develop
      null,
      recorder,
    );

    final trigger = provider.startTrigger();
    await tester.pump(const Duration(seconds: 5));
    await trigger;
    expect(provider.isSosActive, isTrue);
    expect(provider.isRecordingEvidence, isTrue);

    await provider.stopActiveSos();
    expect(provider.isSosActive, isFalse);
    expect(provider.isRecordingEvidence, isFalse);
    expect(recorder.savedOwnerUserId, 'user-1');
    expect(recorder.savedSosRequestId, repository.requests.single.id);
    expect(repository.closedSosId, repository.requests.single.id);
    provider.dispose();
  });

  test('initialize restores an active SOS and starts pending sync', () async {
    final repository = _FakeSosRepository()
      ..requests.add(_FakeSosRepository.sos());
<<<<<<< HEAD
    final provider = SosProvider(repository, _FakeLocationRepository());
=======
    final provider = SosProvider(repository, _FakeLocationService());
>>>>>>> origin/develop

    await provider.initialize();
    expect(provider.isSosActive, isTrue);
    expect(provider.lastSosId, repository.requests.single.id);
    expect(repository.synchronizeCalls, 1);
    provider.dispose();
  });
}

class _FakeSosRepository implements SosRepository {
  _FakeSosRepository({
    this.sosMessage = 'I am in danger',
    this.autoRecordEvidence = false,
  });

  final String sosMessage;
  final bool autoRecordEvidence;
  final List<SosModel> requests = [];
  String? closedSosId;
  int synchronizeCalls = 0;

  static SosModel sos() => SosModel(
    id: '018f47a0-7b7c-7000-8000-000000000001',
    ownerUserId: 'user-1',
    status: SosStatus.open,
    messageSnapshot: 'Help',
    settingsSnapshot: const {},
    latitude: 10,
    longitude: 106,
    locationCapturedAt: DateTime.utc(2026),
    dangerLevel: 'high',
    createdAt: DateTime.utc(2026),
  );

  @override
  Future<UserModel?> getCurrentUser() async => UserModel(
    id: 'user-1',
    fullName: 'Test User',
    email: 'test@example.com',
    phoneNumber: '0900000000',
    contentTemplate: sosMessage,
    autoRecordEvidence: autoRecordEvidence,
  );

  @override
  Future<void> enqueueOfflineRequest(SosModel request) async =>
      requests.add(request);

  @override
  Future<void> enqueueClose(String sosId, DateTime closedAt) async {
    closedSosId = sosId;
  }

  @override
  Future<List<SosModel>> getActiveRequests() async => requests;

  @override
  Future<String?> getLastSyncError(String sosId) async => null;

  @override
  Future<bool> hasPermanentFailure(String sosId) async => false;

  @override
  Future<bool> hasRetryablePendingRequests() async => false;

  @override
  Future<int> synchronizePendingRequests() async {
    synchronizeCalls++;
    return requests.length;
  }

  @override
  Future<bool> trySyncRequest(String sosId) async => true;

  @override
  Future<bool> trySyncClose(String sosId) async => true;
}

<<<<<<< HEAD
class _FakeSosEvidenceRecorder implements SosEvidenceRepository {
=======
class _FakeSosEvidenceRecorder implements SosEvidenceRecorder {
>>>>>>> origin/develop
  bool started = false;
  String? savedOwnerUserId;
  String? savedSosRequestId;

  @override
  bool get isRecording => started && savedSosRequestId == null;

  @override
  Future<bool> requestPermission() async => true;

  @override
  Future<bool> start() async {
    started = true;
    return true;
  }
<<<<<<< HEAD
=======

  @override
  Future<void> stopAndSave({
    required String ownerUserId,
    required String sosRequestId,
  }) async {
    savedOwnerUserId = ownerUserId;
    savedSosRequestId = sosRequestId;
  }

  @override
  Future<void> cancel() async {}

  @override
  Future<void> dispose() async {}
}
>>>>>>> origin/develop

  @override
<<<<<<< HEAD
  Future<void> stopAndSave({
    required String ownerUserId,
    required String sosRequestId,
  }) async {
    savedOwnerUserId = ownerUserId;
    savedSosRequestId = sosRequestId;
  }
=======
  Future<Position?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
  }) async => _position;
>>>>>>> origin/develop

  @override
  Future<void> cancel() async {}

  @override
  Future<void> dispose() async {}
}

class _FakeLocationRepository implements LocationRepository {
  @override
  Future<DeviceLocation> getCurrentPosition() async => _position;

  @override
  Future<DeviceLocation?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
  }) async => _position;

  @override
  Future<DeviceLocation?> getLastKnownPositionOrNull() async => _position;

  @override
  Stream<DeviceLocation> watchPosition() => Stream.value(_position);

  static final _position = DeviceLocation(
    longitude: 106.7009,
    latitude: 10.7769,
    timestamp: DateTime.utc(2026, 9, 26),
    accuracy: 5,
  );
}
