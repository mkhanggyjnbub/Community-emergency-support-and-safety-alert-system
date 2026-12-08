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
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT062-08] TrackSOS_AcknowledgedServerId_UpdatesRemoteWithoutCreateOutbox": "[UT403-01] UpdateLocation_AcknowledgedServerId_UpdatesRemoteWithoutCreateOutbox",
  "[UT062-09] TrackSOS_ForeignOrUnacknowledgedRequest_RejectsWithoutRemoteCall": "[UT403-02] UpdateLocation_ForeignOrUnacknowledgedRequest_RejectsWithoutRemoteCall",
  "[UT062-01] TriggerSOS_PendingCreate_SyncsAndMarksSuccess": "[UT062-01] TrySyncRequest_PendingCreate_SyncsAndMarksSuccess",
  "[UT062-02] TriggerSOS_MissingOrForeignOwner_PausesWithoutCreate": "[UT062-02] TrySyncRequest_MissingOrForeignOwner_PausesWithoutCreate",
  "[UT062-03] TriggerSOS_MissingLocalRequest_StopsBeforeOwnerLookup": "[UT062-03] TrySyncRequest_MissingLocalRequest_StopsBeforeOwnerLookup",
  "[UT062-04] TriggerSOS_ExpiredSession_MarksAuthRequired": "[UT062-04] TrySyncRequest_ExpiredSession_MarksAuthRequired",
  "[UT062-05] TriggerSOS_Timeout_StoresRetryableError": "[UT062-05] TrySyncRequest_Timeout_StoresRetryableError",
  "[UT062-07] TriggerSOS_ConnectionFailure_HidesRawEndpointDetails": "[UT062-07] TrySyncRequest_ConnectionFailure_HidesRawEndpointDetails",
  "[UT062-06] TriggerSOS_PermanentFailure_MarksCreateAndCloseFailed": "[UT062-06] TrySyncRequest_PermanentFailure_MarksCreateAndCloseFailed",
  "[UT063-01] CancelSOS_OwnedServerRequest_ClosesAndMarksSuccess": "[UT063-01] TrySyncClose_OwnedServerRequest_ClosesAndMarksSuccess",
  "[UT063-02] CancelSOS_UnacknowledgedRequest_CreatesBeforeClose": "[UT063-02] TrySyncClose_UnacknowledgedRequest_CreatesBeforeClose",
  "[UT063-03] CancelSOS_PermanentCreateFailure_StopsBeforeClose": "[UT063-03] TrySyncClose_PermanentCreateFailure_StopsBeforeClose",
  "[UT063-04] CancelSOS_ForeignOwner_PausesWithoutRemoteClose": "[UT063-04] TrySyncClose_ForeignOwner_PausesWithoutRemoteClose",
  "[UT063-05] CancelSOS_Timeout_StoresRetryableError": "[UT063-05] TrySyncClose_Timeout_StoresRetryableError",
  "[UT064-01] TriggerAndCancelSOS_PendingCreateAndClose_ReturnsProcessedCount": "[UT064-01] SynchronizePendingRequests_PendingCreateAndClose_ReturnsProcessedCount",
  "[UT064-02] TriggerAndCancelSOS_MissingUser_SkipsPendingQueue": "[UT064-02] SynchronizePendingRequests_MissingUser_SkipsPendingQueue",
  "[UT064-03] TriggerAndCancelSOS_EmptyQueues_ReturnsZero": "[UT064-03] SynchronizePendingRequests_EmptyQueues_ReturnsZero"
};


void main() {
  setUpAll(() {
    registerFallbackValue(_sos());
    registerFallbackValue(DateTime.utc(2026));
    registerFallbackValue(StateError('fallback'));
  });

  // Chức năng UC-5.6 View SOS Tracking. Mục đích: kiểm tra SOS đã có mã server thuộc chủ hiện tại; kết quả mong đợi: gửi vị trí bằng mã server một lần và không ghi lại hàng đợi tạo.
  // Arrange: chuẩn bị SOS đã có mã server thuộc chủ hiện tại; Act: gọi repository theo tình huống; Assert: gửi vị trí bằng mã server một lần và không ghi lại hàng đợi tạo.
  test(
    reportCaseTitle('[UT062-08] TrackSOS_AcknowledgedServerId_UpdatesRemoteWithoutCreateOutbox', reportTitles),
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

  // Chức năng UC-5.6 View SOS Tracking. Mục đích: kiểm tra người dùng khác, SOS chưa có mã server hoặc SOS không tồn tại; kết quả mong đợi: báo StateError và không gọi API cập nhật vị trí.
  // Arrange: chuẩn bị người dùng khác, SOS chưa có mã server hoặc SOS không tồn tại; Act: gọi repository theo tình huống; Assert: báo StateError và không gọi API cập nhật vị trí.
  test(
    reportCaseTitle('[UT062-09] TrackSOS_ForeignOrUnacknowledgedRequest_RejectsWithoutRemoteCall', reportTitles),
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

  // Chức năng UC-5.2 Trigger SOS. Mục đích: kiểm tra SOS cục bộ chờ tạo và API trả mã server; kết quả mong đợi: đánh dấu đồng bộ thành công với mã server.
  // Arrange: chuẩn bị SOS cục bộ chờ tạo và API trả mã server; Act: gọi repository theo tình huống; Assert: đánh dấu đồng bộ thành công với mã server.
  test(reportCaseTitle('[UT062-01] TriggerSOS_PendingCreate_SyncsAndMarksSuccess', reportTitles), () async {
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

  // Chức năng UC-5.2 Trigger SOS. Mục đích: kiểm tra chưa đăng nhập hoặc người dùng không sở hữu SOS; kết quả mong đợi: đánh dấu cần xác thực và không gửi yêu cầu tạo.
  // Arrange: chuẩn bị chưa đăng nhập hoặc người dùng không sở hữu SOS; Act: gọi repository theo tình huống; Assert: đánh dấu cần xác thực và không gửi yêu cầu tạo.
  test(
    reportCaseTitle('[UT062-02] TriggerSOS_MissingOrForeignOwner_PausesWithoutCreate', reportTitles),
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

  // Chức năng UC-5.2 Trigger SOS. Mục đích: kiểm tra không có SOS cục bộ; kết quả mong đợi: trả false trước khi đọc người dùng hoặc gọi API.
  // Arrange: chuẩn bị không có SOS cục bộ; Act: gọi repository theo tình huống; Assert: trả false trước khi đọc người dùng hoặc gọi API.
  test(reportCaseTitle('[UT062-03] TriggerSOS_MissingLocalRequest_StopsBeforeOwnerLookup', reportTitles), () async {
    final harness = _Harness(sos: null, user: _user());

    expect(await harness.repository.trySyncRequest('missing'), isFalse);
    verifyNever(() => harness.storage.readCurrentUser());
    verifyNever(() => harness.api.create(any()));
  });

  // Chức năng UC-5.2 Trigger SOS. Mục đích: kiểm tra API tạo SOS trả HTTP 401; kết quả mong đợi: đánh dấu cần xác thực và không ghi lỗi thử lại.
  // Arrange: chuẩn bị API tạo SOS trả HTTP 401; Act: gọi repository theo tình huống; Assert: đánh dấu cần xác thực và không ghi lỗi thử lại.
  test(reportCaseTitle('[UT062-04] TriggerSOS_ExpiredSession_MarksAuthRequired', reportTitles), () async {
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

  // Chức năng UC-5.2 Trigger SOS. Mục đích: kiểm tra API tạo SOS hết thời gian chờ; kết quả mong đợi: ghi thông báo thử lại an toàn.
  // Arrange: chuẩn bị API tạo SOS hết thời gian chờ; Act: gọi repository theo tình huống; Assert: ghi thông báo thử lại an toàn.
  test(reportCaseTitle('[UT062-05] TriggerSOS_Timeout_StoresRetryableError', reportTitles), () async {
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

  // Chức năng UC-5.2 Trigger SOS. Mục đích: kiểm tra API ném lỗi kết nối chứa địa chỉ nội bộ; kết quả mong đợi: lưu thông báo thân thiện, không lộ địa chỉ hay tên exception.
  // Arrange: chuẩn bị API ném lỗi kết nối chứa địa chỉ nội bộ; Act: gọi repository theo tình huống; Assert: lưu thông báo thân thiện, không lộ địa chỉ hay tên exception.
  test(reportCaseTitle('[UT062-07] TriggerSOS_ConnectionFailure_HidesRawEndpointDetails', reportTitles), () async {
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

  // Chức năng UC-5.2 Trigger SOS; UC-5.3 Cancel SOS. Mục đích: kiểm tra lỗi tạo SOS vĩnh viễn từ API; kết quả mong đợi: đánh dấu lỗi vĩnh viễn cho CREATE và UPDATE.
  // Arrange: chuẩn bị lỗi tạo SOS vĩnh viễn từ API; Act: gọi repository theo tình huống; Assert: đánh dấu lỗi vĩnh viễn cho CREATE và UPDATE.
  test(
    reportCaseTitle('[UT062-06] TriggerSOS_PermanentFailure_MarksCreateAndCloseFailed', reportTitles),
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

  // Chức năng UC-5.3 Cancel SOS. Mục đích: kiểm tra SOS có mã server và thuộc chủ hiện tại; kết quả mong đợi: đóng SOS với lý do đã chọn và đánh dấu đồng bộ thành công.
  // Arrange: chuẩn bị SOS có mã server và thuộc chủ hiện tại; Act: gọi repository theo tình huống; Assert: đóng SOS với lý do đã chọn và đánh dấu đồng bộ thành công.
  test(reportCaseTitle('[UT063-01] CancelSOS_OwnedServerRequest_ClosesAndMarksSuccess', reportTitles), () async {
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

  // Chức năng UC-5.3 Cancel SOS. Mục đích: kiểm tra SOS đã yêu cầu đóng nhưng chưa có mã server; kết quả mong đợi: tạo trên server trước rồi mới đóng.
  // Arrange: chuẩn bị SOS đã yêu cầu đóng nhưng chưa có mã server; Act: gọi repository theo tình huống; Assert: tạo trên server trước rồi mới đóng.
  test(
    reportCaseTitle('[UT063-02] CancelSOS_UnacknowledgedRequest_CreatesBeforeClose', reportTitles),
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

  // Chức năng UC-5.3 Cancel SOS. Mục đích: kiểm tra lượt tạo trước đó lỗi vĩnh viễn; kết quả mong đợi: đánh dấu lỗi UPDATE vĩnh viễn và không gọi API đóng.
  // Arrange: chuẩn bị lượt tạo trước đó lỗi vĩnh viễn; Act: gọi repository theo tình huống; Assert: đánh dấu lỗi UPDATE vĩnh viễn và không gọi API đóng.
  test(
    reportCaseTitle('[UT063-03] CancelSOS_PermanentCreateFailure_StopsBeforeClose', reportTitles),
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

  // Chức năng UC-5.3 Cancel SOS. Mục đích: kiểm tra SOS thuộc người khác; kết quả mong đợi: đánh dấu cần xác thực và không gọi API đóng.
  // Arrange: chuẩn bị SOS thuộc người khác; Act: gọi repository theo tình huống; Assert: đánh dấu cần xác thực và không gọi API đóng.
  test(reportCaseTitle('[UT063-04] CancelSOS_ForeignOwner_PausesWithoutRemoteClose', reportTitles), () async {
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

  // Chức năng UC-5.3 Cancel SOS. Mục đích: kiểm tra API đóng SOS hết thời gian chờ; kết quả mong đợi: ghi thông báo thử lại an toàn.
  // Arrange: chuẩn bị API đóng SOS hết thời gian chờ; Act: gọi repository theo tình huống; Assert: ghi thông báo thử lại an toàn.
  test(reportCaseTitle('[UT063-05] CancelSOS_Timeout_StoresRetryableError', reportTitles), () async {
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

  // Chức năng UC-5.2 Trigger SOS; UC-5.3 Cancel SOS. Mục đích: kiểm tra hai yêu cầu tạo và một yêu cầu đóng đang chờ; kết quả mong đợi: đồng bộ ba yêu cầu và trả số lượng ba.
  // Arrange: chuẩn bị hai yêu cầu tạo và một yêu cầu đóng đang chờ; Act: gọi repository theo tình huống; Assert: đồng bộ ba yêu cầu và trả số lượng ba.
  test(
    reportCaseTitle('[UT064-01] TriggerAndCancelSOS_PendingCreateAndClose_ReturnsProcessedCount', reportTitles),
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

  // Chức năng UC-5.2 Trigger SOS; UC-5.3 Cancel SOS. Mục đích: kiểm tra không có người dùng đăng nhập; kết quả mong đợi: trả không và không đọc hàng đợi.
  // Arrange: chuẩn bị không có người dùng đăng nhập; Act: gọi repository theo tình huống; Assert: trả không và không đọc hàng đợi.
  test(reportCaseTitle('[UT064-02] TriggerAndCancelSOS_MissingUser_SkipsPendingQueue', reportTitles), () async {
    final harness = _Harness(sos: null, user: null);

    expect(await harness.repository.synchronizePendingRequests(), 0);
    verifyNever(() => harness.dao.resumeAuthPausedForOwner(any()));
    verifyNever(() => harness.dao.getReadySosIds(any()));
  });

  // Chức năng UC-5.2 Trigger SOS; UC-5.3 Cancel SOS. Mục đích: kiểm tra các hàng đợi tạo và đóng đều rỗng; kết quả mong đợi: trả không và không gọi API.
  // Arrange: chuẩn bị các hàng đợi tạo và đóng đều rỗng; Act: gọi repository theo tình huống; Assert: trả không và không gọi API.
  test(
    reportCaseTitle('[UT064-03] TriggerAndCancelSOS_EmptyQueues_ReturnsZero', reportTitles),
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
