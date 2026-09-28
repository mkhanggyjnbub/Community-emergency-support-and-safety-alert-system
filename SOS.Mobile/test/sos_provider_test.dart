import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:community_emergency_sos/services/sos_evidence_recorder.dart';
import 'package:community_emergency_sos/services/storage_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';

void main() {
  testWidgets('does not create SOS before countdown finishes', (tester) async {
    final repository = _FakeSosRepository();
    final provider = SosProvider(
      repository,
      _FakeStorageService(sosMessage: 'Hãy giúp tôi ngay'),
      _FakeLocationService(),
    );

    final trigger = provider.startTrigger(shortcut: 'Medical');
    await tester.pump(const Duration(seconds: 4));

    expect(repository.requests, isEmpty);
    expect(provider.triggerState, SosTriggerState.countingDown);

    await tester.pump(const Duration(seconds: 1));
    await trigger;

    expect(repository.requests, hasLength(1));
    expect(repository.requests.single.ownerUserId, 'user-1');
    expect(repository.requests.single.messageSnapshot, 'Hãy giúp tôi ngay');
    expect(repository.requests.single.settingsSnapshot['shortcut'], 'Medical');
    expect(provider.triggerState, SosTriggerState.saved);
    provider.dispose();
  });

  testWidgets('cancelling countdown discards the SOS attempt', (tester) async {
    final repository = _FakeSosRepository();
    final provider = SosProvider(
      repository,
      _FakeStorageService(),
      _FakeLocationService(),
    );

    final trigger = provider.startTrigger();
    await tester.pump(const Duration(seconds: 1));
    provider.cancelCountdown();
    await tester.pump(const Duration(seconds: 5));
    await trigger;

    expect(repository.requests, isEmpty);
    expect(provider.triggerState, SosTriggerState.idle);
    provider.dispose();
  });

  testWidgets('records from SOS activation until stop and saves evidence', (
    tester,
  ) async {
    final repository = _FakeSosRepository();
    final recorder = _FakeSosEvidenceRecorder();
    final provider = SosProvider(
      repository,
      _AutoRecordStorageService(),
      _FakeLocationService(),
      null,
      recorder,
    );

    final trigger = provider.startTrigger();
    await tester.pump(const Duration(seconds: 5));
    await trigger;

    expect(provider.isSosActive, isTrue);
    expect(provider.isRecordingEvidence, isTrue);
    expect(recorder.started, isTrue);

    await provider.stopActiveSos();

    expect(provider.isSosActive, isFalse);
    expect(provider.isRecordingEvidence, isFalse);
    expect(recorder.savedOwnerUserId, 'user-1');
    expect(recorder.savedSosRequestId, repository.requests.single.id);
    provider.dispose();
  });
}

class _FakeSosRepository implements SosRepository {
  final List<SosModel> requests = [];

  @override
  Future<void> enqueueOfflineRequest(SosModel request) async {
    requests.add(request);
  }

  @override
  Future<List<SosModel>> getActiveRequests() async => requests;

  @override
  Future<String?> getLastSyncError(String sosId) async => null;

  @override
  Future<int> synchronizePendingRequests() async => requests.length;

  @override
  Future<bool> trySyncRequest(String sosId) async => true;
}

class _FakeStorageService extends StorageService {
  _FakeStorageService({this.sosMessage = 'Tôi đang gặp nguy hiểm'});

  final String sosMessage;

  @override
  Future<UserModel?> readCurrentUser() async {
    return UserModel(
      id: 'user-1',
      fullName: 'Test User',
      email: 'test@example.com',
      phoneNumber: '0900000000',
      contentTemplate: sosMessage,
    );
  }
}

class _AutoRecordStorageService extends StorageService {
  @override
  Future<UserModel?> readCurrentUser() async => const UserModel(
    id: 'user-1',
    fullName: 'Test User',
    email: 'test@example.com',
    contentTemplate: 'Emergency message',
    autoRecordEvidence: true,
  );
}

class _FakeSosEvidenceRecorder implements SosEvidenceRecorder {
  bool started = false;
  String? savedOwnerUserId;
  String? savedSosRequestId;

  @override
  bool get isRecording => started && savedSosRequestId == null;

  @override
  Future<bool> start() async {
    started = true;
    return true;
  }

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

class _FakeLocationService extends LocationService {
  @override
  Future<Position?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
  }) async {
    return _position;
  }

  @override
  Future<Position?> getLastKnownPositionOrNull() async => _position;

  static final _position = Position(
    longitude: 106.7009,
    latitude: 10.7769,
    timestamp: DateTime.utc(2026, 9, 26),
    accuracy: 5,
    altitude: 0,
    altitudeAccuracy: 0,
    heading: 0,
    headingAccuracy: 0,
    speed: 0,
    speedAccuracy: 0,
  );
}
