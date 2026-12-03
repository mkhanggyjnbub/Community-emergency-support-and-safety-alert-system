import 'dart:async';

import 'package:community_emergency_sos/data/local/dao/sos_dao.dart';
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/sos_api.dart';
import 'package:community_emergency_sos/data/repositories/local_first_sos_repository.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/services/storage_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:mocktail/mocktail.dart';

void main() {
  setUpAll(() {
    registerFallbackValue(_sos());
    registerFallbackValue(DateTime.utc(2026));
    registerFallbackValue(StateError('fallback'));
  });

  test(
    'live location uses acknowledged server ID without changing the create outbox',
    () async {
      final request = _sos(serverSosId: 'server-1');
      final harness = _Harness(sos: request, user: _user());
      final capturedAt = DateTime.now().toUtc();
      when(
        () => harness.api.updateLocation(
          'server-1',
          latitude: 10.2,
          longitude: 106.2,
          accuracyM: 5,
          capturedAt: capturedAt,
        ),
      ).thenAnswer((_) async {});
      await harness.repository.updateLocation(
        'sos-1',
        latitude: 10.2,
        longitude: 106.2,
        accuracyM: 5,
        capturedAt: capturedAt,
      );
      verify(
        () => harness.api.updateLocation(
          'server-1',
          latitude: 10.2,
          longitude: 106.2,
          accuracyM: 5,
          capturedAt: capturedAt,
        ),
      ).called(1);
      expect(request.latitude, 10);
      verifyNever(() => harness.dao.insertSosWithSyncQueue(any()));
    },
  );

  test(
    'live location rejects foreign users and SOS without acknowledgement',
    () async {
      for (final harness in [
        _Harness(
          sos: _sos(serverSosId: 'server-1'),
          user: _user(id: 'other'),
        ),
        _Harness(sos: _sos(), user: _user()),
        _Harness(sos: null, user: _user()),
      ]) {
        await expectLater(
          harness.repository.updateLocation(
            'sos-1',
            latitude: 10.2,
            longitude: 106.2,
            accuracyM: 5,
            capturedAt: DateTime.now(),
          ),
          throwsStateError,
        );
        verifyNever(
          () => harness.api.updateLocation(
            any(),
            latitude: any(named: 'latitude'),
            longitude: any(named: 'longitude'),
            accuracyM: any(named: 'accuracyM'),
            capturedAt: any(named: 'capturedAt'),
          ),
        );
      }
    },
  );

  test('UT062-01 trySyncRequest marks a successful create', () async {
    final harness = _Harness(sos: _sos(), user: _user());
    harness.stubCreateClaim();
    when(() => harness.api.create(any())).thenAnswer((_) async => 'server-1');
    when(
      () => harness.dao.markSyncSuccess(
        sosId: any(named: 'sosId'),
        serverSosId: any(named: 'serverSosId'),
      ),
    ).thenAnswer((_) async {});

    expect(await harness.repository.trySyncRequest('sos-1'), isTrue);
    verify(() => harness.api.create(any())).called(1);
    verify(
      () =>
          harness.dao.markSyncSuccess(sosId: 'sos-1', serverSosId: 'server-1'),
    ).called(1);
  });

  test(
    'UT062-02 trySyncRequest pauses work for a missing or foreign user',
    () async {
      for (final user in <UserModel?>[null, _user(id: 'other-user')]) {
        final harness = _Harness(sos: _sos(), user: user);
        when(
          () => harness.dao.markAuthRequired('sos-1'),
        ).thenAnswer((_) async {});

        expect(await harness.repository.trySyncRequest('sos-1'), isFalse);
        verify(() => harness.dao.markAuthRequired('sos-1')).called(1);
        verifyNever(() => harness.dao.claimCreateForSync(any()));
        verifyNever(() => harness.api.create(any()));
      }
    },
  );

  test('UT062-03 trySyncRequest stops when the local SOS is missing', () async {
    final harness = _Harness(sos: null, user: _user());

    expect(await harness.repository.trySyncRequest('missing'), isFalse);
    verifyNever(() => harness.storage.readCurrentUser());
    verifyNever(() => harness.api.create(any()));
  });

  test('UT062-04 trySyncRequest maps HTTP 401 to AUTH_REQUIRED', () async {
    final harness = _Harness(sos: _sos(), user: _user());
    harness.stubCreateClaim();
    when(
      () => harness.api.create(any()),
    ).thenThrow(const ApiException(401, 'Expired session.'));
    when(() => harness.dao.markAuthRequired('sos-1')).thenAnswer((_) async {});

    expect(await harness.repository.trySyncRequest('sos-1'), isFalse);
    verify(() => harness.dao.markAuthRequired('sos-1')).called(1);
    verifyNever(() => harness.dao.markSyncRetry(any(), any()));
  });

  test('UT062-05 trySyncRequest stores a retryable timeout', () async {
    final harness = _Harness(sos: _sos(), user: _user());
    harness.stubCreateClaim();
    final timeout = TimeoutException('Timed out.');
    when(() => harness.api.create(any())).thenThrow(timeout);
    when(
      () => harness.dao.markSyncRetry('sos-1', any()),
    ).thenAnswer((_) async {});

    expect(await harness.repository.trySyncRequest('sos-1'), isFalse);
    verify(
      () => harness.dao.markSyncRetry(
        'sos-1',
        'The server did not respond in time. Check your network connection.',
      ),
    ).called(1);
  });

  test('UT062-05b trySyncRequest hides raw connection details', () async {
    final harness = _Harness(sos: _sos(), user: _user());
    harness.stubCreateClaim();
    final connectionError = http.ClientException(
      'Connection refused at http://127.0.0.1:5080/api/sosrequest',
    );
    when(() => harness.api.create(any())).thenThrow(connectionError);
    when(
      () => harness.dao.markSyncRetry('sos-1', any()),
    ).thenAnswer((_) async {});

    expect(await harness.repository.trySyncRequest('sos-1'), isFalse);
    final captured =
        verify(
              () => harness.dao.markSyncRetry('sos-1', captureAny()),
            ).captured.single
            as String;
    expect(captured, contains('backend is running'));
    expect(captured, isNot(contains('127.0.0.1')));
    expect(captured, isNot(contains('ClientException')));
  });

  test(
    'UT062-06 trySyncRequest stores permanent create and close failures',
    () async {
      final harness = _Harness(sos: _sos(), user: _user());
      harness.stubCreateClaim();
      const error = ApiException(400, 'Invalid SOS.');
      when(() => harness.api.create(any())).thenThrow(error);
      when(
        () => harness.dao.markSyncPermanentFailure('sos-1', any(), error),
      ).thenAnswer((_) async {});

      expect(await harness.repository.trySyncRequest('sos-1'), isFalse);
      verify(
        () => harness.dao.markSyncPermanentFailure('sos-1', 'CREATE', error),
      ).called(1);
      verify(
        () => harness.dao.markSyncPermanentFailure('sos-1', 'UPDATE', error),
      ).called(1);
    },
  );

  test('UT063-01 trySyncClose closes an owned server SOS', () async {
    final harness = _Harness(
      sos: _sos(serverSosId: 'server-1'),
      user: _user(),
    );
    harness.stubReadyClose();
    when(
      () => harness.api.close(
        any(),
        any(),
        reasonCode: any(named: 'reasonCode'),
        reasonDetail: any(named: 'reasonDetail'),
      ),
    ).thenAnswer((_) async {});
    when(
      () => harness.dao.markCloseSyncSuccess('sos-1'),
    ).thenAnswer((_) async {});

    expect(await harness.repository.trySyncClose('sos-1'), isTrue);
    verify(
      () => harness.api.close(
        any(),
        DateTime.utc(2026, 1, 2),
        reasonCode: 'safe',
        reasonDetail: null,
      ),
    ).called(1);
    verify(() => harness.dao.markCloseSyncSuccess('sos-1')).called(1);
  });

  test(
    'UT063-02 trySyncClose creates before closing when server ID is absent',
    () async {
      final dao = _SosDaoMock();
      final api = _SosApiMock();
      final storage = _StorageServiceMock();
      final local = _sos();
      final synced = _sos(serverSosId: 'server-1');
      var reads = 0;
      when(() => dao.getById('sos-1')).thenAnswer((_) async {
        reads++;
        // trySyncClose reads once, then trySyncRequest reads the still-local SOS.
        // Only the reload after markSyncSuccess may expose the server ID.
        return reads <= 2 ? local : synced;
      });
      when(() => storage.readCurrentUser()).thenAnswer((_) async => _user());
      when(
        () => dao.hasPermanentFailure('sos-1'),
      ).thenAnswer((_) async => false);
      when(() => dao.claimCreateForSync('sos-1')).thenAnswer((_) async => true);
      when(() => api.create(local)).thenAnswer((_) async => 'server-1');
      when(
        () => dao.markSyncSuccess(sosId: 'sos-1', serverSosId: 'server-1'),
      ).thenAnswer((_) async {});
      _stubCloseQueue(dao);
      when(
        () => api.close(
          synced,
          any(),
          reasonCode: any(named: 'reasonCode'),
          reasonDetail: any(named: 'reasonDetail'),
        ),
      ).thenAnswer((_) async {});
      when(() => dao.markCloseSyncSuccess('sos-1')).thenAnswer((_) async {});
      final repository = LocalFirstSosRepository(dao, api, storage);

      expect(await repository.trySyncClose('sos-1'), isTrue);
      verify(() => api.create(local)).called(1);
      verify(
        () => api.close(
          synced,
          DateTime.utc(2026, 1, 2),
          reasonCode: 'safe',
          reasonDetail: null,
        ),
      ).called(1);
    },
  );

  test(
    'UT063-03 trySyncClose propagates a permanent create rejection',
    () async {
      final harness = _Harness(sos: _sos(), user: _user());
      when(
        () => harness.dao.hasPermanentFailure('sos-1'),
      ).thenAnswer((_) async => true);
      when(
        () => harness.dao.markSyncPermanentFailure('sos-1', 'UPDATE', any()),
      ).thenAnswer((_) async {});

      expect(await harness.repository.trySyncClose('sos-1'), isFalse);
      verify(
        () => harness.dao.markSyncPermanentFailure(
          'sos-1',
          'UPDATE',
          any(that: isA<StateError>()),
        ),
      ).called(1);
      verifyNever(
        () => harness.api.close(
          any(),
          any(),
          reasonCode: any(named: 'reasonCode'),
          reasonDetail: any(named: 'reasonDetail'),
        ),
      );
    },
  );

  test('UT063-04 trySyncClose pauses a foreign owner close', () async {
    final harness = _Harness(
      sos: _sos(serverSosId: 'server-1'),
      user: _user(id: 'other-user'),
    );
    when(
      () => harness.dao.markAuthRequired('sos-1', operation: 'UPDATE'),
    ).thenAnswer((_) async {});

    expect(await harness.repository.trySyncClose('sos-1'), isFalse);
    verify(
      () => harness.dao.markAuthRequired('sos-1', operation: 'UPDATE'),
    ).called(1);
    verifyNever(
      () => harness.api.close(
        any(),
        any(),
        reasonCode: any(named: 'reasonCode'),
        reasonDetail: any(named: 'reasonDetail'),
      ),
    );
  });

  test('UT063-05 trySyncClose stores a retryable timeout', () async {
    final harness = _Harness(
      sos: _sos(serverSosId: 'server-1'),
      user: _user(),
    );
    harness.stubReadyClose();
    final timeout = TimeoutException('Timed out.');
    when(
      () => harness.api.close(
        any(),
        any(),
        reasonCode: any(named: 'reasonCode'),
        reasonDetail: any(named: 'reasonDetail'),
      ),
    ).thenThrow(timeout);
    when(
      () => harness.dao.markCloseSyncRetry('sos-1', any()),
    ).thenAnswer((_) async {});

    expect(await harness.repository.trySyncClose('sos-1'), isFalse);
    verify(
      () => harness.dao.markCloseSyncRetry(
        'sos-1',
        'The server did not respond in time. Check your network connection.',
      ),
    ).called(1);
  });

  test(
    'UT064-01 synchronizePendingRequests counts creates and closes',
    () async {
      final harness = _Harness(sos: _sos(), user: _user());
      when(
        () => harness.dao.resumeAuthPausedForOwner('user-1'),
      ).thenAnswer((_) async {});
      when(
        () => harness.dao.getReadySosIds('user-1'),
      ).thenAnswer((_) async => ['create-1', 'create-2']);
      when(() => harness.dao.getReadySosCloses('user-1')).thenAnswer(
        (_) async => [
          SosCloseQueueItem(sosId: 'close-1', closedAt: DateTime.utc(2026)),
        ],
      );
      for (final id in ['create-1', 'create-2']) {
        final sos = _sos(id: id);
        when(() => harness.dao.getById(id)).thenAnswer((_) async => sos);
        when(
          () => harness.dao.claimCreateForSync(id),
        ).thenAnswer((_) async => true);
        when(
          () => harness.api.create(sos),
        ).thenAnswer((_) async => 'server-$id');
        when(
          () =>
              harness.dao.markSyncSuccess(sosId: id, serverSosId: 'server-$id'),
        ).thenAnswer((_) async {});
      }
      final closeSos = _sos(id: 'close-1', serverSosId: 'server-close');
      when(
        () => harness.dao.getById('close-1'),
      ).thenAnswer((_) async => closeSos);
      when(
        () => harness.dao.claimCloseForSync('close-1'),
      ).thenAnswer((_) async => true);
      when(
        () => harness.api.close(
          closeSos,
          any(),
          reasonCode: any(named: 'reasonCode'),
          reasonDetail: any(named: 'reasonDetail'),
        ),
      ).thenAnswer((_) async {});
      when(
        () => harness.dao.markCloseSyncSuccess('close-1'),
      ).thenAnswer((_) async {});

      expect(await harness.repository.synchronizePendingRequests(), 3);
      verify(() => harness.dao.resumeAuthPausedForOwner('user-1')).called(1);
    },
  );

  test('UT064-02 synchronizePendingRequests skips without a user', () async {
    final harness = _Harness(sos: null, user: null);

    expect(await harness.repository.synchronizePendingRequests(), 0);
    verifyNever(() => harness.dao.resumeAuthPausedForOwner(any()));
    verifyNever(() => harness.dao.getReadySosIds(any()));
  });

  test(
    'UT064-03 synchronizePendingRequests returns zero for empty queues',
    () async {
      final harness = _Harness(sos: null, user: _user());
      when(
        () => harness.dao.resumeAuthPausedForOwner('user-1'),
      ).thenAnswer((_) async {});
      when(
        () => harness.dao.getReadySosIds('user-1'),
      ).thenAnswer((_) async => const []);
      when(
        () => harness.dao.getReadySosCloses('user-1'),
      ).thenAnswer((_) async => const []);

      expect(await harness.repository.synchronizePendingRequests(), 0);
      verifyNever(() => harness.api.create(any()));
      verifyNever(
        () => harness.api.close(
          any(),
          any(),
          reasonCode: any(named: 'reasonCode'),
          reasonDetail: any(named: 'reasonDetail'),
        ),
      );
    },
  );
}

class _Harness {
  _Harness({required SosModel? sos, required UserModel? user}) {
    when(() => dao.getById(any())).thenAnswer((_) async => sos);
    when(() => storage.readCurrentUser()).thenAnswer((_) async => user);
  }

  final dao = _SosDaoMock();
  final api = _SosApiMock();
  final storage = _StorageServiceMock();

  late final repository = LocalFirstSosRepository(dao, api, storage);

  void stubCreateClaim() {
    when(() => dao.claimCreateForSync('sos-1')).thenAnswer((_) async => true);
  }

  void stubReadyClose() => _stubCloseQueue(dao);
}

void _stubCloseQueue(_SosDaoMock dao) {
  when(() => dao.getReadySosCloses('user-1')).thenAnswer(
    (_) async => [
      SosCloseQueueItem(sosId: 'sos-1', closedAt: DateTime.utc(2026, 1, 2)),
    ],
  );
  when(() => dao.claimCloseForSync('sos-1')).thenAnswer((_) async => true);
}

UserModel _user({String id = 'user-1'}) =>
    UserModel(id: id, fullName: 'User', email: '$id@example.test');

SosModel _sos({String id = 'sos-1', String? serverSosId}) => SosModel(
  id: id,
  ownerUserId: 'user-1',
  serverSosId: serverSosId,
  status: SosStatus.open,
  messageSnapshot: 'Help',
  settingsSnapshot: const {},
  latitude: 10,
  longitude: 106,
  locationCapturedAt: DateTime.utc(2026),
  dangerLevel: 'high',
  createdAt: DateTime.utc(2026),
);

class _SosDaoMock extends Mock implements SosDao {}

class _SosApiMock extends Mock implements SosApi {}

class _StorageServiceMock extends Mock implements StorageService {}
