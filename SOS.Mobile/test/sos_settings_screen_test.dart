import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/sos/sos_settings_screen.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

void main() {
  // Thiết kế nghiệm thu: UTD-05.04-01.
  testWidgets('[UT152-01] SettingSOS_ChangedPreferences_PersistsSelectedValues', (
    tester,
  ) async {
    // Arrange: người dùng đang đăng nhập với cài đặt SOS mặc định.
    final sessionRepository = _FakeSessionRepository();
    final sessionProvider = SessionProvider(sessionRepository);
    final sosProvider = SosProvider(_UnusedSosRepository(), LocationService());
    final notificationProvider = NotificationProvider(
      _FakeNotificationRepository(),
    );
    addTearDown(sessionProvider.dispose);
    addTearDown(sosProvider.dispose);
    addTearDown(notificationProvider.dispose);
    await sessionProvider.initialize();

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: sessionProvider),
          ChangeNotifierProvider.value(value: sosProvider),
          ChangeNotifierProvider.value(value: notificationProvider),
        ],
        child: const MaterialApp(home: SosSettingsScreen()),
      ),
    );
    await tester.pumpAndSettle();

    // Act: đổi ba tùy chọn và lưu cấu hình SOS.
    final supporterSwitch = find.byKey(
      const Key('sos-notify-supporters-switch'),
    );
    await tester.scrollUntilVisible(
      supporterSwitch,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(supporterSwitch);
    await tester.pumpAndSettle();

    final safetyCircleSwitch = find.byKey(
      const Key('sos-notify-safety-circle-switch'),
    );
    await tester.scrollUntilVisible(
      safetyCircleSwitch,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(safetyCircleSwitch);
    await tester.pumpAndSettle();

    final contactSettingSwitch = find.byKey(
      const Key('sos-use-contact-settings-switch'),
    );
    await tester.scrollUntilVisible(
      contactSettingSwitch,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(contactSettingSwitch);
    await tester.pumpAndSettle();

    final saveButton = find.text('Save SOS settings');
    await tester.scrollUntilVisible(
      saveButton,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(saveButton);
    await tester.pumpAndSettle();

    // Assert: kho phiên nhận đúng giá trị mới của từng tùy chọn.
    expect(sessionRepository.notifyContacts, isFalse);
    expect(sessionRepository.notifySafetyCircle, isTrue);
    expect(sessionRepository.useContactSettings, isFalse);
  });
}

class _FakeNotificationRepository implements NotificationRepository {
  @override
  Future<void> deleteNotification(String id) => throw UnimplementedError();

  @override
  Future<NotificationDetail> getDetail(String id) => throw UnimplementedError();

  @override
  Future<List<NotificationModel>> getNotifications() async => const [];
}

class _FakeSessionRepository implements SessionRepository {
  UserModel? user = const UserModel(
    id: 'user-1',
    fullName: 'Test User',
    email: 'test@example.com',
    contentTemplate: 'Please help me',
    notifyContacts: true,
  );
  bool? notifyContacts;
  bool? notifySafetyCircle;
  bool? useContactSettings;

  @override
  Future<void> clearSession() async => user = null;

  @override
  Future<void> establishSession(UserModel user, String accessToken) async {
    this.user = user;
  }

  @override
  Future<String?> readAccessToken() async => 'token';

  @override
  Future<UserModel?> readCurrentUser() async => user;

  @override
  Future<UserModel?> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
    required bool notifyContacts,
    required bool notifySafetyCircle,
    required bool useContactSettings,
  }) async {
    this.notifyContacts = notifyContacts;
    this.notifySafetyCircle = notifySafetyCircle;
    this.useContactSettings = useContactSettings;
    user = user?.copyWith(
      contentTemplate: message,
      autoRecordEvidence: autoRecordEvidence,
      notifyContacts: notifyContacts,
      notifySafetyCircle: notifySafetyCircle,
      useContactSettings: useContactSettings,
    );
    return user;
  }
}

class _UnusedSosRepository implements SosRepository {
  @override
  Future<void> markCompletedByServer(String sosId) async {}

  @override
  Future<void> enqueueClose(
    String sosId,
    DateTime closedAt, {
    String reasonCode = 'safe',
    String? reasonDetail,
  }) async {}

  @override
  Future<void> enqueueOfflineRequest(SosModel request) async {}

  @override
  Future<List<SosModel>> getActiveRequests() async => const [];

  @override
  Future<List<ActiveSosMapItem>> getVisibleActiveRequests() async => const [];

  @override
  Future<UserModel?> getCurrentUser() async => null;

  @override
  Future<String?> getLastSyncError(String sosId) async => null;

  @override
  Future<bool> hasPermanentFailure(String sosId) async => false;

  @override
  Future<bool> hasRetryablePendingRequests() async => false;

  @override
  Future<int> synchronizePendingRequests() async => 0;

  @override
  Future<bool> trySyncClose(String sosId) async => false;

  @override
  Future<bool> trySyncRequest(String sosId) async => false;
}
