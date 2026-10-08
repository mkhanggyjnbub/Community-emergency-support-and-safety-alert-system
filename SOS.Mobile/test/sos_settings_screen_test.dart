import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/sos/sos_settings_screen.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('saves the live-location preference from SOS settings', (
    tester,
  ) async {
    final sessionRepository = _FakeSessionRepository();
    final sessionProvider = SessionProvider(sessionRepository);
    final sosProvider = SosProvider(_UnusedSosRepository(), LocationService());
    final notificationProvider = NotificationProvider(
      _NotificationRepositoryFake(),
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

    await tester.drag(find.byType(ListView), const Offset(0, -500));
    await tester.pumpAndSettle();
    final locationSwitch = find.byKey(
      const Key('sos-share-live-location-switch'),
    );
    await tester.tap(locationSwitch);
    await tester.pumpAndSettle();
    expect(tester.widget<SwitchListTile>(locationSwitch).value, isFalse);

    await tester.drag(find.byType(ListView), const Offset(0, -300));
    await tester.pumpAndSettle();
    final saveButton = find.text('Lưu cài đặt SOS');
    await tester.tap(saveButton);
    await tester.pumpAndSettle();

    expect(sessionRepository.shareLiveLocation, isFalse);
    expect(sessionRepository.notifyContacts, isFalse);
    expect(sessionRepository.useContactSettings, isFalse);
    expect(sessionProvider.currentUser?.shareLiveLocation, isFalse);
  });
}

class _NotificationRepositoryFake implements NotificationRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class _FakeSessionRepository implements SessionRepository {
  UserModel? user = const UserModel(
    id: 'user-1',
    fullName: 'Test User',
    email: 'test@example.com',
    contentTemplate: 'Please help me',
    notifyContacts: true,
    shareLiveLocation: true,
  );
  bool? shareLiveLocation;
  bool? notifyContacts;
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
    required bool useContactSettings,
    required bool shareLiveLocation,
  }) async {
    this.shareLiveLocation = shareLiveLocation;
    this.notifyContacts = notifyContacts;
    this.useContactSettings = useContactSettings;
    user = user?.copyWith(
      contentTemplate: message,
      autoRecordEvidence: autoRecordEvidence,
      notifyContacts: notifyContacts,
      useContactSettings: useContactSettings,
      shareLiveLocation: shareLiveLocation,
    );
    return user;
  }
}

class _UnusedSosRepository implements SosRepository {
  @override
  Future<void> enqueueClose(String sosId, DateTime closedAt) async {}

  @override
  Future<void> enqueueOfflineRequest(SosModel request) async {}

  @override
  Future<List<SosModel>> getActiveRequests() async => const [];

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
