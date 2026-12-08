import 'dart:async';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_countdown_timer_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_shortcut_repository.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/sos_shortcut_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/presentation/screens/sos/sos_tracking_screen.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:community_emergency_sos/services/emergency_contact_dispatcher.dart';
import 'package:community_emergency_sos/services/sos_evidence_recorder.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:provider/provider.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT150-12] UpdateSOSCountdownTimer_AuthenticatedOwner_RestoresSavesAndDeletes": "[UT497-01] SosProviderInitializeSaveCountdownTimerDurationDeleteCo_AuthenticatedOwner_RestoresSavesAndDeletes",
  "[UT100-95] TrackSOS_MissingServerId_WaitsWithoutQuery": "[UT501-01] RefreshSupportStatus_MissingServerId_WaitsWithoutQuery",
  "[UT090-06] ViewSOSShortcuts_CurrentOwner_RestoresSavedSlots": "[UT496-01] SosProviderInitializeLoadShortcuts_CurrentOwner_RestoresSavedSlots",
  "[UT090-01] CreateSOSShortcut_OneConfiguredSlot_PersistsFourSlotLayout": "[UT498-01] SosProviderSaveShortcuts_OneConfiguredSlot_PersistsFourSlotLayout",
  "[UT090-02] UpdateSOSShortcut_ChangedOwner_RejectsWithoutSaving": "[UT498-02] SosProviderSaveShortcuts_ChangedOwner_RejectsWithoutSaving",
  "[UT090-03] CreateSOSShortcut_FifthSlot_TruncatesToFour": "[UT498-03] SosProviderSaveShortcuts_FifthSlot_TruncatesToFour",
  "[UT090-04] CreateSOSShortcut_UnauthenticatedPreview_KeepsOnlyLocalState": "[UT498-04] SosProviderSaveShortcuts_UnauthenticatedPreview_KeepsOnlyLocalState",
  "[UT090-05] UpdateSOSShortcut_PersistenceFailure_RetainsPriorState": "[UT498-05] SosProviderSaveShortcuts_PersistenceFailure_RetainsPriorState",
  "[UT100-96] TrackSOS_SupporterAccepted_UpdatesWithoutDoubleCounting": "[UT500-01] ReceiveSupporterAccepted_SupporterAccepted_UpdatesWithoutDoubleCounting",
  "[UT100-97] TrackSOS_ExistingActiveSos_RestoresRescueCount": "[UT089-01] Initialize_ExistingActiveSos_RestoresRescueCount",
  "[UT100-98] TrackSOS_ExistingRescue_RestoresContactAndProgress": "[UT501-02] RefreshSupportStatus_ExistingRescue_RestoresContactAndProgress",
  "UT089-01 initialize restores active SOS and starts pending sync": "[UT495-01] RestoreOrClearCurrentSOSState_InitializeRestoresActiveSOSAndStartsPendingSync_UT08901InitializeRestoresActiveSOSAndStartsPendingSync",
  "UT089-02 initialize clears state after authentication is lost": "[UT495-02] RestoreOrClearCurrentSOSState_InitializeClearsStateAfterAuthenticationIsLost_UT08902InitializeClearsStateAfterAuthenticationIsLost",
  "UT089-03 initialize exposes repository failure as retry pending": "[UT495-03] RestoreOrClearCurrentSOSState_RepositoryFailureAsRetryPending_ExposesRepositoryFailureAsRetryPending",
  "UT089-04 initialize does not reload the same owner twice": "[UT495-04] RestoreOrClearCurrentSOSState_InitializeDoesNotReloadTheSameOwnerTwice_UT08904InitializeDoesNotReloadTheSameOwnerTwice",
  "[UT131-91] ViewSOSCompletion_StaleLocalIdentity_LoadsRequestedConfirmation": "[UT499-01] LoadCompletionConfirmation_StaleLocalIdentity_LoadsRequestedConfirmation"
};


void main() {
  testWidgets(
    reportCaseTitle('[UT100-94] TrackSOS_FiveSecondWindow_SendsNewestAndStopsOnClose', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị nhiều mẫu GPS trong một cửa sổ năm giây.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh chỉ gửi mẫu mới nhất và ngừng sau khi đóng SOS.
      var now = DateTime.now();
      final repository = _LiveSosRepository()
        ..requests.add(_FakeSosRepository.sos());
      final location = _LiveSosLocation();
      final provider = SosProvider(
        repository,
        location,
        null,
        null,
        null,
        null,
        null,
        null,
        () => now,
      );
      await provider.initialize();
      location.emit(_gps(now, 10.1));
      await tester.pump();
      expect(repository.sent.map((s) => s.latitude), [10.1]);
      location.emit(_gps(now.add(const Duration(seconds: 1)), 10.2));
      location.emit(_gps(now.add(const Duration(seconds: 2)), 10.3));
      await tester.pump();
      expect(repository.sent, hasLength(1));
      expect(provider.activeLatitude, 10.3);
      expect(
        repository.requests.single.latitude,
        10,
      ); // Original create/outbox payload stays stable.
      now = now.add(const Duration(seconds: 5));
      await tester.pump(const Duration(seconds: 5));
      expect(repository.sent.map((s) => s.latitude), [10.1, 10.3]);
      await provider.stopActiveSos();
      await tester.pump();
      expect(location.positions.hasListener, isFalse);
      location.emit(_gps(now.add(const Duration(seconds: 1)), 10.4));
      await tester.pump();
      expect(repository.sent, hasLength(2));
      provider.dispose();
      await location.positions.close();
    },
  );

  testWidgets(
    reportCaseTitle('[UT100-92] TrackSOS_ServerAcknowledgement_RetriesNewestGpsSample', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị SOS chưa có mã máy chủ và lần gửi đầu lỗi.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh giữ tọa độ mới nhất để gửi lại sau xác nhận.
      var now = DateTime.now();
      final repository = _LiveSosRepository()
        ..requests.add(_FakeSosRepository.sos(acknowledged: false));
      final location = _LiveSosLocation();
      final provider = SosProvider(
        repository,
        location,
        null,
        null,
        null,
        null,
        null,
        null,
        () => now,
      );
      await provider.initialize();
      location.emit(_gps(now, 10.1));
      await tester.pump();
      expect(repository.sent, isEmpty);
      repository.requests[0] = _FakeSosRepository.sos();
      repository.uploadError = const ApiException(503, 'Unavailable');
      await provider.synchronizePendingRequests();
      await tester.pump();
      expect(repository.sent, hasLength(1));
      expect(provider.locationUpdateError, isNotNull);
      location.emit(_gps(now.add(const Duration(seconds: 1)), 10.2));
      await tester.pump();
      repository.uploadError = null;
      now = now.add(const Duration(seconds: 5));
      await tester.pump(const Duration(seconds: 5));
      expect(repository.sent.last.latitude, 10.2);
      expect(provider.locationUpdateError, isNull);
      provider.dispose();
      await location.positions.close();
    },
  );

  testWidgets(reportCaseTitle('[UT100-93] TrackSOS_OldSession_DropsLateLocationAndError', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị đổi phiên trong khi cập nhật GPS chưa xong.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh không ghi đè dữ liệu của phiên mới.
    final now = DateTime.now();
    final repository = _LiveSosRepository()
      ..requests.add(_FakeSosRepository.sos());
    final pending = Completer<void>();
    repository.uploadWait = pending.future;
    final location = _LiveSosLocation();
    final provider = SosProvider(
      repository,
      location,
      null,
      null,
      null,
      null,
      null,
      null,
      () => now,
    );
    await provider.initialize();
    location.emit(_gps(now, 10.2));
    await tester.pump();
    location.emit(_gps(now.subtract(const Duration(seconds: 1)), 10.1));
    await tester.pump();
    expect(provider.activeLatitude, 10.2);
    provider.clearSession();
    pending.complete();
    await tester.pump();
    expect(provider.activeLatitude, isNull);
    expect(provider.locationUpdateError, isNull);
    expect(location.positions.hasListener, isFalse);
    expect(repository.sent, hasLength(1));
    provider.dispose();
    await location.positions.close();
  });

  testWidgets(reportCaseTitle('[UT100-91] TrackSOS_ServerClosed_StopsGpsAndRetries', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị máy chủ từ chối cập nhật vì SOS đã đóng.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh dừng gửi vị trí và xóa SOS đang hiển thị.
    final now = DateTime.now();
    final repository = _LiveSosRepository()
      ..requests.add(_FakeSosRepository.sos());
    final location = _LiveSosLocation();
    final provider = SosProvider(
      repository,
      location,
      null,
      null,
      null,
      null,
      null,
      null,
      () => now,
    );
    await provider.initialize();
    repository.uploadError = const ApiException(409, 'Closed');
    location.emit(_gps(now, 10.1));
    await tester.pump();
    expect(location.positions.hasListener, isFalse);
    expect(provider.locationUpdateError, contains('rejected'));
    await tester.pump(const Duration(seconds: 20));
    expect(repository.sent, hasLength(1));
    await provider.receiveCompletionClosed(repository.requests.single.id);
    expect(provider.isSosActive, isFalse);
    provider.dispose();
    await location.positions.close();
  });

  // Chức năng UC-7.1; UC-7.4; UC-7.5; cấp độ Unit. Mục đích: kiểm tra repository giả lập có 45 giây của người dùng hiện tại; kết quả mong đợi: provider đọc 45 giây, lưu 120 giây và xóa đúng chủ.
  // Arrange: chuẩn bị repository giả lập có 45 giây của người dùng hiện tại; Act: gọi SosProvider.initialize; saveCountdownTimerDuration; deleteCountdownTimer; Assert: provider đọc 45 giây, lưu 120 giây và xóa đúng chủ.
  test(
    reportCaseTitle('[UT150-12] UpdateSOSCountdownTimer_AuthenticatedOwner_RestoresSavesAndDeletes', reportTitles),
    () async {
      final countdownTimers = _FakeCountdownTimerRepository()
        ..durations['user-1'] = 45;
      final provider = SosProvider(
        _FakeSosRepository(),
        _FakeLocationService(),
        null,
        null,
        null,
        null,
        null,
        countdownTimers,
      );

      await provider.initialize();

      expect(provider.countdownTimerLoaded, isTrue);
      expect(provider.savedCountdownTimerSeconds, 45);

      await provider.saveCountdownTimerDuration(120);
      expect(countdownTimers.durations['user-1'], 120);
      expect(provider.savedCountdownTimerSeconds, 120);

      await provider.deleteCountdownTimer();
      expect(countdownTimers.durations['user-1'], isNull);
      expect(provider.savedCountdownTimerSeconds, isNull);
      provider.dispose();
    },
  );

  test(reportCaseTitle('[UT100-95] TrackSOS_MissingServerId_WaitsWithoutQuery', reportTitles), () async {
    // Arrange: Chuẩn bị SOS cục bộ chưa được máy chủ xác nhận.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh không truy vấn theo dõi khi chưa có mã máy chủ.
    final repository = _FakeSosRepository()
      ..requests.add(_FakeSosRepository.sos(acknowledged: false));
    final provider = SosProvider(repository, _FakeLocationService());
    await provider.initialize();
    await provider.refreshSupportStatus();
    // A sync count for other outbox operations is not acknowledgement of this SOS.
    expect(provider.syncState, SosSyncState.success);
    expect(provider.activeSos?.serverSosId, isNull);
    expect(repository.trackingCalls, 0);
    provider.dispose();
  });
  // Chức năng UC-6.2; cấp độ Unit. Mục đích: kiểm tra repository giả lập có slot y tế của người dùng hiện tại; kết quả mong đợi: provider nạp đúng slot và truy vấn đúng chủ sở hữu.
  // Arrange: chuẩn bị repository giả lập có slot y tế của người dùng hiện tại; Act: gọi SosProvider.initialize; _loadShortcuts; Assert: provider nạp đúng slot và truy vấn đúng chủ sở hữu.
  test(reportCaseTitle('[UT090-06] ViewSOSShortcuts_CurrentOwner_RestoresSavedSlots', reportTitles), () async {
    final shortcuts = _FakeShortcutRepository(
      saved: const [
        SosShortcutItem(name: 'Medical', type: SosShortcutType.medical),
        null,
        null,
        null,
      ],
    );
    final provider = SosProvider(
      _FakeSosRepository(),
      _FakeLocationService(),
      null,
      null,
      null,
      shortcuts,
    );

    await provider.initialize();

    expect(provider.shortcuts.first?.name, 'Medical');
    expect(provider.shortcuts.first?.type, SosShortcutType.medical);
    expect(shortcuts.loadedOwnerId, 'user-1');
    provider.dispose();
  });

  // Chức năng UC-6.1; cấp độ Unit. Mục đích: kiểm tra một slot Family trong danh sách bốn vị trí; kết quả mong đợi: lưu đúng chủ sở hữu, bốn slot và vị trí của Family.
  // Arrange: chuẩn bị một slot Family trong danh sách bốn vị trí; Act: gọi SosProvider.saveShortcuts; Assert: lưu đúng chủ sở hữu, bốn slot và vị trí của Family.
  test(
    reportCaseTitle('[UT090-01] CreateSOSShortcut_OneConfiguredSlot_PersistsFourSlotLayout', reportTitles),
    () async {
      final shortcuts = _FakeShortcutRepository();
      final provider = SosProvider(
        _FakeSosRepository(),
        _FakeLocationService(),
        null,
        null,
        null,
        shortcuts,
      );
      await provider.initialize();
      const next = [
        null,
        SosShortcutItem(name: 'Family', type: SosShortcutType.family),
        null,
        null,
      ];

      await provider.saveShortcuts(next);

      expect(shortcuts.savedOwner?.id, 'user-1');
      expect(shortcuts.saved, hasLength(4));
      expect(shortcuts.saved?[1]?.name, 'Family');
      expect(provider.shortcuts[1]?.name, 'Family');
      provider.dispose();
    },
  );

  // Chức năng UC-6.4; cấp độ Unit. Mục đích: kiểm tra provider đã nạp user-1 nhưng phiên đổi sang user-2; kết quả mong đợi: báo lỗi phiên và không lưu dưới chủ mới.
  // Arrange: chuẩn bị provider đã nạp user-1 nhưng phiên đổi sang user-2; Act: gọi SosProvider.saveShortcuts; Assert: báo lỗi phiên và không lưu dưới chủ mới.
  test(
    reportCaseTitle('[UT090-02] UpdateSOSShortcut_ChangedOwner_RejectsWithoutSaving', reportTitles),
    () async {
      final repository = _FakeSosRepository();
      final shortcuts = _FakeShortcutRepository();
      final provider = SosProvider(
        repository,
        _FakeLocationService(),
        null,
        null,
        null,
        shortcuts,
      );
      await provider.initialize();
      repository.userId = 'user-2';

      await expectLater(
        provider.saveShortcuts(const []),
        throwsA(
          isA<StateError>().having(
            (error) => error.message,
            'message',
            'Your sign-in session has changed. Please sign in again.',
          ),
        ),
      );

      expect(shortcuts.savedOwner, isNull);
      provider.dispose();
    },
  );

  // Chức năng UC-6.1; cấp độ Unit. Mục đích: kiểm tra đầu vào có năm slot; kết quả mong đợi: lưu và trả đúng bốn slot đầu.
  // Arrange: chuẩn bị đầu vào có năm slot; Act: gọi SosProvider.saveShortcuts; Assert: lưu và trả đúng bốn slot đầu.
  test(reportCaseTitle('[UT090-03] CreateSOSShortcut_FifthSlot_TruncatesToFour', reportTitles), () async {
    final shortcuts = _FakeShortcutRepository();
    final provider = SosProvider(
      _FakeSosRepository(),
      _FakeLocationService(),
      null,
      null,
      null,
      shortcuts,
    );
    await provider.initialize();
    final values = List<SosShortcutItem?>.generate(
      5,
      (index) =>
          SosShortcutItem(name: 'Shortcut $index', type: SosShortcutType.other),
    );

    await provider.saveShortcuts(values);

    expect(shortcuts.saved, hasLength(4));
    expect(shortcuts.saved?.last?.name, 'Shortcut 3');
    expect(provider.shortcuts, hasLength(4));
    provider.dispose();
  });

  // Chức năng UC-6.1; cấp độ Unit. Mục đích: kiểm tra repository không có người dùng đăng nhập; kết quả mong đợi: hiển thị bản nháp bốn slot nhưng không lưu vào chủ sở hữu.
  // Arrange: chuẩn bị repository không có người dùng đăng nhập; Act: gọi SosProvider.saveShortcuts; Assert: hiển thị bản nháp bốn slot nhưng không lưu vào chủ sở hữu.
  test(
    reportCaseTitle('[UT090-04] CreateSOSShortcut_UnauthenticatedPreview_KeepsOnlyLocalState', reportTitles),
    () async {
      final repository = _FakeSosRepository()..authenticated = false;
      final shortcuts = _FakeShortcutRepository();
      final provider = SosProvider(
        repository,
        _FakeLocationService(),
        null,
        null,
        null,
        shortcuts,
      );

      await provider.saveShortcuts(const [
        SosShortcutItem(name: 'Preview', type: SosShortcutType.other),
      ]);

      expect(provider.shortcuts.first?.name, 'Preview');
      expect(provider.shortcuts, hasLength(4));
      expect(shortcuts.savedOwner, isNull);
      provider.dispose();
    },
  );

  // Chức năng UC-6.4; cấp độ Unit. Mục đích: kiểm tra repository giả lập ném lỗi đầy bộ nhớ; kết quả mong đợi: chuyển tiếp lỗi, báo lỗi và giữ danh sách trước đó.
  // Arrange: chuẩn bị repository giả lập ném lỗi đầy bộ nhớ; Act: gọi SosProvider.saveShortcuts; Assert: chuyển tiếp lỗi, báo lỗi và giữ danh sách trước đó.
  test(
    reportCaseTitle('[UT090-05] UpdateSOSShortcut_PersistenceFailure_RetainsPriorState', reportTitles),
    () async {
      final shortcuts = _FakeShortcutRepository(
        saveError: StateError('Disk full'),
      );
      final provider = SosProvider(
        _FakeSosRepository(),
        _FakeLocationService(),
        null,
        null,
        null,
        shortcuts,
      );
      await provider.initialize();
      final before = provider.shortcuts;

      await expectLater(
        provider.saveShortcuts(const [
          SosShortcutItem(name: 'Unsaved', type: SosShortcutType.other),
        ]),
        throwsA(isA<StateError>()),
      );

      expect(provider.shortcutErrorMessage, contains('Disk full'));
      expect(provider.shortcuts, same(before));
      provider.dispose();
    },
  );

  // Thiết kế nghiệm thu: UTD-07.02-01 (hết thời gian và gửi SOS).
  testWidgets(reportCaseTitle('[UT062-91] TriggerSOS_BeforeCountdownEnds_DelaysCreation', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị đếm ngược cho phím tắt Medical.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh chờ hết đếm ngược rồi chỉ tạo một SOS.
    final repository = _FakeSosRepository(sosMessage: 'Please help me now');
    final provider = SosProvider(repository, _FakeLocationService());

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
    expect(provider.activationSerial, 1);
    expect(provider.activeSos?.id, repository.requests.single.id);
    provider.dispose();
  });

  testWidgets(reportCaseTitle('[UT062-92] TriggerSOS_ZeroCountdown_CreatesImmediately', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị ghi đè thời gian đếm ngược thành không.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh tạo SOS ngay và lưu cấu hình đã áp dụng.
    final repository = _FakeSosRepository(sosMessage: 'Please help me now');
    final provider = SosProvider(repository, _FakeLocationService());

    await provider.startTrigger(countdownSecondsOverride: 0);

    expect(repository.requests, hasLength(1));
    expect(repository.requests.single.messageSnapshot, 'Please help me now');
    expect(repository.requests.single.settingsSnapshot['countdownSeconds'], 0);
    provider.dispose();
  });

  test(
    reportCaseTitle('[UT100-96] TrackSOS_SupporterAccepted_UpdatesWithoutDoubleCounting', reportTitles),
    () async {
      // Arrange: Chuẩn bị nhận lại sự kiện cùng người hỗ trợ.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh cập nhật ngay và không đếm trùng.
      final repository = _FakeSosRepository()
        ..requests.add(_FakeSosRepository.sos());
      final provider = SosProvider(repository, _FakeLocationService());
      await provider.initialize();

      provider.receiveSupporterAccepted(
        notificationId: 'notification-1',
        sosRequestId: repository.requests.single.id,
        supporterName: 'Nguyen Van An',
      );
      provider.receiveSupporterAccepted(
        notificationId: 'notification-1',
        sosRequestId: repository.requests.single.id,
        supporterName: 'Nguyen Van An',
      );

      expect(provider.activeSosAccepted, isTrue);
      expect(provider.activeSupporterCount, 1);
      expect(provider.latestSupporterName, 'Nguyen Van An');
      provider.dispose();
    },
  );

  test(reportCaseTitle('[UT100-97] TrackSOS_ExistingActiveSos_RestoresRescueCount', reportTitles), () async {
    // Arrange: Chuẩn bị API có SOS đang hoạt động và hai người hỗ trợ.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh khôi phục trạng thái nhận hỗ trợ và số lượng.
    final request = _FakeSosRepository.sos();
    final repository = _FakeSosRepository()
      ..requests.add(request)
      ..visibleRequests = [
        ActiveSosMapItem(
          id: request.id,
          requesterUserId: request.ownerUserId,
          requesterName: 'Test User',
          latitude: request.latitude,
          longitude: request.longitude,
          locationCapturedAt: request.locationCapturedAt,
          dangerLevel: request.dangerLevel,
          status: 'active',
          triggeredAt: request.createdAt,
          acceptedSupporterCount: 2,
        ),
      ]
      ..tracking = SosTrackingSnapshot(
        sosRequestId: request.id,
        acceptedSupporterCount: 2,
        supporters: const [],
      );
    final provider = SosProvider(repository, _FakeLocationService());

    await provider.initialize();

    expect(provider.activeSosAccepted, isTrue);
    expect(provider.activeSupporterCount, 2);
    provider.dispose();
  });

  test(reportCaseTitle('[UT100-98] TrackSOS_ExistingRescue_RestoresContactAndProgress', reportTitles), () async {
    // Arrange: Chuẩn bị API theo dõi trả người cứu hộ đã đến và yêu cầu hỗ trợ thêm.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh khôi phục liên hệ, tiến độ và yêu cầu hỗ trợ thêm.
    final request = _FakeSosRepository.sos();
    final repository = _FakeSosRepository()
      ..requests.add(request)
      ..tracking = SosTrackingSnapshot(
        sosRequestId: '018f47a0-7b7c-7000-8000-000000000001',
        acceptedSupporterCount: 1,
        supporters: const [
          SosTrackingSupporter(
            rescueRequestId: 'rescue-1',
            supporterUserId: 'supporter-1',
            supporterName: 'Tran Minh',
            supporterAvatarUrl: 'https://example.test/supporter.jpg',
            supporterPhoneNumber: '0909123456',
            status: 'arrived',
          ),
        ],
        additionalRescueRequests: [
          SosTrackingAdditionalRescueRequest(
            id: 'additional-1',
            requestingRescueRequestId: 'rescue-1',
            requestingSupporterUserId: 'supporter-1',
            reason: 'Need medical assistance',
            requestedSupporterCount: 2,
            acceptedSupporterCount: 1,
            status: 'active',
            createdAt: DateTime.utc(2026, 11, 14, 2),
            expiresAt: DateTime.utc(2026, 11, 14, 2, 15),
          ),
        ],
      );
    final provider = SosProvider(repository, _FakeLocationService());

    await provider.initialize();

    expect(provider.activeSupporters, hasLength(1));
    expect(provider.activeSupporters.single.supporterPhoneNumber, '0909123456');
    expect(provider.activeSupporters.single.status, 'arrived');
    expect(provider.activeSupporterCount, 1);
    expect(provider.activeAdditionalRescueRequests, hasLength(1));
    expect(
      provider.activeAdditionalRescueRequests.single.requestedSupporterCount,
      2,
    );
    expect(repository.trackingCalls, 1);
    await provider.refreshSupportStatus();
    expect(repository.trackingCalls, 2);
    expect(provider.supportTrackingError, isNull);
    provider.dispose();
  });

  testWidgets(reportCaseTitle('[UT100-99] TrackSOS_ScreenOpened_ReloadsSupporterData', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị mở màn hình theo dõi sau khi đã khởi tạo.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh gọi tải lại dữ liệu người hỗ trợ.
    final request = _FakeSosRepository.sos();
    final repository = _FakeSosRepository()
      ..requests.add(request)
      ..tracking = SosTrackingSnapshot(
        sosRequestId: request.id,
        acceptedSupporterCount: 1,
        supporters: const [
          SosTrackingSupporter(
            rescueRequestId: 'rescue-1',
            supporterUserId: 'supporter-1',
            supporterName: 'Tran Minh',
            status: 'accepted',
          ),
        ],
      );
    final provider = SosProvider(repository, _FakeLocationService());
    await provider.initialize();
    final initialCalls = repository.trackingCalls;

    await tester.pumpWidget(
      ChangeNotifierProvider<SosProvider>.value(
        value: provider,
        child: const MaterialApp(home: SosTrackingScreen()),
      ),
    );
    await tester.pump();
    expect(repository.trackingCalls, initialCalls + 1);

    await tester.pumpWidget(const SizedBox.shrink());
    provider.dispose();
  });

  // Thiết kế nghiệm thu: UTD-07.02-01 (hủy trước khi gửi SOS).
  testWidgets(reportCaseTitle('[UT062-93] TriggerSOS_CountdownCancelled_DiscardsAttempt', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị hủy trước khi đếm ngược kết thúc.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh không tạo SOS và quay về chờ.
    final repository = _FakeSosRepository();
    final provider = SosProvider(repository, _FakeLocationService());

    final trigger = provider.startTrigger();
    await tester.pump(const Duration(seconds: 1));
    provider.cancelCountdown();
    await tester.pump(const Duration(seconds: 5));
    await trigger;
    expect(repository.requests, isEmpty);
    expect(provider.triggerState, SosTriggerState.idle);
    provider.dispose();
  });

  testWidgets(reportCaseTitle('[UT063-91] CancelSOS_RecordingActive_SavesEvidenceAndClosure', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị SOS đang hoạt động và ghi bằng chứng.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh dừng ghi, lưu bằng chứng và giữ lý do đóng.
    final repository = _FakeSosRepository(autoRecordEvidence: true);
    final recorder = _FakeSosEvidenceRecorder();
    final provider = SosProvider(
      repository,
      _FakeLocationService(),
      null,
      recorder,
    );

    final trigger = provider.startTrigger();
    await tester.pump(const Duration(seconds: 5));
    await trigger;
    expect(provider.isSosActive, isTrue);
    expect(provider.isRecordingEvidence, isTrue);

    await provider.stopActiveSos(
      reasonCode: 'other',
      reasonDetail: 'A family member arrived.',
    );
    expect(provider.isSosActive, isFalse);
    expect(provider.isRecordingEvidence, isFalse);
    expect(recorder.savedOwnerUserId, 'user-1');
    expect(recorder.savedSosRequestId, repository.requests.single.id);
    expect(repository.closedSosId, repository.requests.single.id);
    expect(repository.closeReasonCode, 'other');
    expect(repository.closeReasonDetail, 'A family member arrived.');
    provider.dispose();
  });

  testWidgets(reportCaseTitle('[UT062-94] TriggerSOS_RecordingDisabled_DoesNotStartRecorder', reportTitles), (
    tester,
  ) async {
    // Arrange: Chuẩn bị tắt cấu hình ghi tự động.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh vẫn phát SOS và không bật ghi âm.
    final repository = _FakeSosRepository(autoRecordEvidence: false);
    final recorder = _FakeSosEvidenceRecorder();
    final provider = SosProvider(
      repository,
      _FakeLocationService(),
      null,
      recorder,
    );

    final trigger = provider.startTrigger();
    await tester.pump(const Duration(seconds: 5));
    await trigger;

    expect(provider.isSosActive, isTrue);
    expect(provider.isRecordingEvidence, isFalse);
    expect(recorder.startCalls, 0);
    expect(
      repository.requests.single.settingsSnapshot['autoRecordEvidence'],
      isFalse,
    );
    provider.dispose();
  });

  testWidgets(
    reportCaseTitle('[UT062-95] TriggerSOS_ShortcutOverrides_AppliesRecordingAndCircleSettings', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị phím tắt ghi đè ghi âm và thông báo vòng an toàn.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh áp dụng cấu hình của phím tắt.
      final repository = _FakeSosRepository(autoRecordEvidence: false);
      final recorder = _FakeSosEvidenceRecorder();
      final provider = SosProvider(
        repository,
        _FakeLocationService(),
        null,
        recorder,
      );

      final trigger = provider.startTrigger(
        shortcut: 'Custom',
        autoRecordEvidence: true,
        notifySafetyCircle: true,
      );
      await tester.pump(const Duration(seconds: 5));
      await trigger;

      expect(provider.isRecordingEvidence, isTrue);
      expect(provider.activeLatitude, 10.7769);
      expect(provider.activeLongitude, 106.7009);
      expect(
        repository.requests.single.settingsSnapshot['autoRecordEvidence'],
        isTrue,
      );
      expect(
        repository.requests.single.settingsSnapshot['notifySafetyCircle'],
        isTrue,
      );
      expect(
        repository.requests.single.settingsSnapshot,
        isNot(contains('shareLiveLocation')),
      );

      await provider.stopActiveSos();
      expect(recorder.savedSosRequestId, repository.requests.single.id);
      expect(provider.activeLatitude, isNull);
      provider.dispose();
    },
  );

  testWidgets(
    reportCaseTitle('[UT062-96] TriggerSOS_MicrophoneUnavailable_PreservesActiveRequest', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị không cấp quyền micro khi phát SOS.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh giữ SOS hoạt động và hiển thị lỗi ghi âm.
      final repository = _FakeSosRepository(autoRecordEvidence: true);
      final recorder = _FakeSosEvidenceRecorder(startResult: false);
      final provider = SosProvider(
        repository,
        _FakeLocationService(),
        null,
        recorder,
      );

      final trigger = provider.startTrigger();
      await tester.pump(const Duration(seconds: 5));
      await trigger;

      expect(provider.isSosActive, isTrue);
      expect(provider.isRecordingEvidence, isFalse);
      expect(recorder.startCalls, 1);
      expect(provider.recordingErrorMessage, isNotNull);
      expect(repository.requests, hasLength(1));
      provider.dispose();
    },
  );

  test(
    reportCaseTitle('UT089-01 initialize restores active SOS and starts pending sync', reportTitles),
    () async {
      final repository = _FakeSosRepository()
        ..requests.add(_FakeSosRepository.sos());
      final provider = SosProvider(repository, _FakeLocationService());

      await provider.initialize();
      expect(provider.isSosActive, isTrue);
      expect(provider.lastSosId, repository.requests.single.id);
      expect(repository.synchronizeCalls, 1);
      provider.dispose();
    },
  );

  test(
    reportCaseTitle('UT089-02 initialize clears state after authentication is lost', reportTitles),
    () async {
      final repository = _FakeSosRepository()
        ..requests.add(_FakeSosRepository.sos());
      final provider = SosProvider(repository, _FakeLocationService());
      await provider.initialize();
      repository.authenticated = false;

      await provider.initialize();

      expect(provider.isSosActive, isFalse);
      expect(provider.lastSosId, isNull);
      expect(provider.readyForPrefetch, isFalse);
      provider.dispose();
    },
  );

  test(
    reportCaseTitle('UT089-03 initialize exposes repository failure as retry pending', reportTitles),
    () async {
      final repository = _FakeSosRepository(
        currentUserError: StateError('Storage unavailable'),
      );
      final provider = SosProvider(repository, _FakeLocationService());

      await provider.initialize();

      expect(provider.syncState, SosSyncState.retryPending);
      expect(provider.syncErrorMessage, contains('Storage unavailable'));
      provider.dispose();
    },
  );

  test(reportCaseTitle('UT089-04 initialize does not reload the same owner twice', reportTitles), () async {
    final repository = _FakeSosRepository();
    final shortcuts = _FakeShortcutRepository();
    final provider = SosProvider(
      repository,
      _FakeLocationService(),
      null,
      null,
      null,
      shortcuts,
    );

    await provider.initialize();
    await provider.initialize();

    expect(repository.activeRequestCalls, 1);
    expect(repository.synchronizeCalls, 1);
    expect(shortcuts.loadCalls, 1);
    provider.dispose();
  });

  test(
    reportCaseTitle('[UT131-91] ViewSOSCompletion_StaleLocalIdentity_LoadsRequestedConfirmation', reportTitles),
    () async {
      // Arrange: Chuẩn bị mã SOS cục bộ đã cũ.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh trả xác nhận kết thúc đúng mã máy chủ.
      final confirmation = SosCompletionConfirmation(
        id: 'confirmation-1',
        initiatedByRescueRequestId: 'rescue-1',
        attemptNumber: 1,
        status: 'pending',
        startedAt: DateTime.utc(2026, 11, 23, 12),
        expiresAt: DateTime.utc(2026, 11, 23, 12, 5),
      );
      final repository = _FakeSosRepository()
        ..requests.add(_FakeSosRepository.sos())
        ..tracking = SosTrackingSnapshot(
          sosRequestId: 'server-sos-2',
          supporters: const [],
          completionConfirmation: confirmation,
        );
      final provider = SosProvider(repository, _FakeLocationService());
      addTearDown(provider.dispose);
      await provider.initialize();

      final result = await provider.loadCompletionConfirmation('server-sos-2');

      expect(result, same(confirmation));
    },
  );

  testWidgets(
    reportCaseTitle('[UT062-97] TriggerSOS_ContactsEnabled_DispatchesAfterLocalSave', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị bật gửi tin cho liên hệ khẩn cấp.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh chỉ gửi sau khi có SOS cục bộ với đúng tọa độ.
      final repository = _FakeSosRepository();
      final dispatcher = _FakeEmergencyContactDispatcher();
      final provider = SosProvider(
        repository,
        _FakeLocationService(),
        null,
        null,
        dispatcher,
      );

      final trigger = provider.startTrigger();
      await tester.pump(const Duration(seconds: 5));
      await trigger;
      await tester.pump();

      expect(dispatcher.ownerUserId, 'user-1');
      expect(dispatcher.message, 'I am in danger');
      expect(dispatcher.latitude, 10.7769);
      expect(dispatcher.longitude, 106.7009);
      provider.dispose();
    },
  );

  testWidgets(
    reportCaseTitle('[UT062-98] TriggerSOS_ShortcutDisablesContacts_SuppressesDispatch', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị phím tắt tắt dùng cấu hình liên hệ chung.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh không gửi cho liên hệ khẩn cấp.
      final repository = _FakeSosRepository();
      final dispatcher = _FakeEmergencyContactDispatcher();
      final provider = SosProvider(
        repository,
        _FakeLocationService(),
        null,
        null,
        dispatcher,
      );

      final trigger = provider.startTrigger(
        shortcut: 'Silent shortcut',
        useContactSettings: false,
      );
      await tester.pump(const Duration(seconds: 5));
      await trigger;
      await tester.pump();

      expect(dispatcher.dispatchCalls, 0);
      expect(
        repository.requests.single.settingsSnapshot['useContactSettings'],
        isFalse,
      );
      provider.dispose();
    },
  );
}

class _FakeSosRepository implements SosRepository, SosTrackingRepository {
  _FakeSosRepository({
    this.sosMessage = 'I am in danger',
    this.autoRecordEvidence = false,
    this.currentUserError,
  });

  final String sosMessage;
  final bool autoRecordEvidence;
  final Object? currentUserError;
  final List<SosModel> requests = [];
  List<ActiveSosMapItem> visibleRequests = const [];
  SosTrackingSnapshot? tracking;
  int trackingCalls = 0;
  String? closedSosId;
  String? closeReasonCode;
  String? closeReasonDetail;
  String? serverCompletedSosId;
  int synchronizeCalls = 0;
  int activeRequestCalls = 0;
  bool authenticated = true;
  String userId = 'user-1';

  static SosModel sos({bool acknowledged = true}) => SosModel(
    id: '018f47a0-7b7c-7000-8000-000000000001',
    serverSosId: acknowledged ? '018f47a0-7b7c-7000-8000-000000000001' : null,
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
  Future<UserModel?> getCurrentUser() async {
    if (currentUserError case final error?) throw error;
    if (!authenticated) return null;
    return UserModel(
      id: userId,
      fullName: 'Test User',
      email: 'test@example.com',
      phoneNumber: '0900000000',
      contentTemplate: sosMessage,
      autoRecordEvidence: autoRecordEvidence,
    );
  }

  @override
  Future<void> enqueueOfflineRequest(SosModel request) async =>
      requests.add(request);

  @override
  Future<void> enqueueClose(
    String sosId,
    DateTime closedAt, {
    String reasonCode = 'safe',
    String? reasonDetail,
  }) async {
    closedSosId = sosId;
    closeReasonCode = reasonCode;
    closeReasonDetail = reasonDetail;
  }

  @override
  Future<List<SosModel>> getActiveRequests() async {
    activeRequestCalls++;
    return requests;
  }

  @override
  Future<List<ActiveSosMapItem>> getVisibleActiveRequests() async =>
      visibleRequests;

  @override
  Future<SosTrackingSnapshot> getTracking(String sosRequestId) async {
    trackingCalls++;
    return tracking ?? (throw StateError('Tracking unavailable'));
  }

  @override
  Future<SosCompletionDecision> confirmCompletion(String sosRequestId) async =>
      SosCompletionDecision(
        confirmationId: 'confirmation-1',
        sosRequestId: sosRequestId,
        sosStatus: 'resolved',
        outcome: 'customer_confirmed',
        respondedAt: DateTime.utc(2026, 11, 15),
        autoClosed: false,
      );

  @override
  Future<SosCompletionDecision> continueSupport(
    String sosRequestId, {
    required String reason,
    String? description,
    String? imagePath,
  }) async => SosCompletionDecision(
    confirmationId: 'confirmation-1',
    sosRequestId: sosRequestId,
    sosStatus: 'active',
    outcome: 'continued',
    respondedAt: DateTime.utc(2026, 11, 15),
    autoClosed: false,
  );

  @override
  Future<void> markCompletedByServer(String sosId) async {
    serverCompletedSosId = sosId;
  }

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

class _FakeShortcutRepository implements SosShortcutRepository {
  _FakeShortcutRepository({this.saved, this.saveError});

  List<SosShortcutItem?>? saved;
  final Object? saveError;
  String? loadedOwnerId;
  UserModel? savedOwner;
  int loadCalls = 0;

  @override
  Future<List<SosShortcutItem?>?> getByOwner(String ownerUserId) async {
    loadCalls++;
    loadedOwnerId = ownerUserId;
    return saved;
  }

  @override
  Future<void> saveForOwner(
    UserModel owner,
    List<SosShortcutItem?> shortcuts,
  ) async {
    if (saveError case final error?) throw error;
    savedOwner = owner;
    saved = List.unmodifiable(shortcuts);
  }
}

class _FakeCountdownTimerRepository implements SosCountdownTimerRepository {
  final Map<String, int> durations = <String, int>{};

  @override
  Future<int?> getDurationSeconds(String ownerUserId) async =>
      durations[ownerUserId];

  @override
  Future<void> saveDurationSeconds(String ownerUserId, int seconds) async {
    durations[ownerUserId] = seconds;
  }

  @override
  Future<void> deleteDuration(String ownerUserId) async {
    durations.remove(ownerUserId);
  }
}

class _FakeSosEvidenceRecorder implements SosEvidenceRecorder {
  _FakeSosEvidenceRecorder({this.startResult = true});

  final bool startResult;
  bool started = false;
  int startCalls = 0;
  String? savedOwnerUserId;
  String? savedSosRequestId;

  @override
  bool get isRecording => started && savedSosRequestId == null;

  @override
  Future<bool> requestPermission() async => true;

  @override
  Future<bool> start() async {
    startCalls++;
    started = startResult;
    return startResult;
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
    bool requestIfDenied = true,
  }) async => _position;

  @override
  Future<Position?> getLastKnownPositionOrNull() async => _position;

  @override
  Stream<Position> watchPosition() => const Stream.empty();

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

class _FakeEmergencyContactDispatcher implements EmergencyContactDispatcher {
  int dispatchCalls = 0;
  String? ownerUserId;
  String? message;
  double? latitude;
  double? longitude;

  @override
  Future<EmergencyContactDispatchResult> dispatch({
    required String ownerUserId,
    required String message,
    required double latitude,
    required double longitude,
  }) async {
    dispatchCalls++;
    this.ownerUserId = ownerUserId;
    this.message = message;
    this.latitude = latitude;
    this.longitude = longitude;
    return const EmergencyContactDispatchResult(
      smsSent: 1,
      smsFailed: 0,
      callStarted: true,
      smsPermissionDenied: false,
      callPermissionDenied: false,
      supported: true,
    );
  }
}

Position _gps(DateTime time, double latitude) => Position(
  longitude: 106.7,
  latitude: latitude,
  timestamp: time,
  accuracy: 5,
  altitude: 0,
  altitudeAccuracy: 0,
  heading: 0,
  headingAccuracy: 0,
  speed: 0,
  speedAccuracy: 0,
);

class _LiveSosLocation extends _FakeLocationService {
  final positions = StreamController<Position>.broadcast();
  @override
  Stream<Position> watchSosPosition() => positions.stream;
  void emit(Position position) => positions.add(position);
}

class _LiveSosRepository extends _FakeSosRepository
    implements SosLocationRepository {
  final sent =
      <({String id, double latitude, double longitude, DateTime capturedAt})>[];
  Object? uploadError;
  Future<void>? uploadWait;
  @override
  Future<void> updateLocation(
    String sosRequestId, {
    required double latitude,
    required double longitude,
    required double accuracyM,
    required DateTime capturedAt,
  }) async {
    sent.add((
      id: sosRequestId,
      latitude: latitude,
      longitude: longitude,
      capturedAt: capturedAt,
    ));
    if (uploadWait case final wait?) await wait;
    if (uploadError case final error?) throw error;
  }
}
