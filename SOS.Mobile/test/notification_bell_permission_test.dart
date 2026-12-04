import 'package:community_emergency_sos/app/routes.dart';
import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/presentation/components/notification_bell.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/services/notification_permission_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('first bell tap guides notification permission and settings', (
    tester,
  ) async {
    final permission = _FakePermissionService();
    final provider = NotificationProvider(_EmptyNotificationRepository());
    addTearDown(provider.dispose);
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: MaterialApp(
          home: Scaffold(
            appBar: AppBar(
              actions: [NotificationBell(permissionService: permission)],
            ),
          ),
          routes: {
            AppRoutes.notifications: (_) => const Scaffold(body: Text('Inbox')),
          },
        ),
      ),
    );

    await tester.tap(find.byTooltip('Notifications'));
    await tester.pumpAndSettle();
    expect(find.text('Enable SOS notifications'), findsOneWidget);
    await tester.tap(find.text('Continue to settings'));
    await tester.pumpAndSettle();

    expect(permission.openSettingsCount, 1);
    expect(find.text('Inbox'), findsOneWidget);
  });

  testWidgets('settings check failure still opens inbox without error toast', (
    tester,
  ) async {
    final provider = NotificationProvider(_EmptyNotificationRepository());
    addTearDown(provider.dispose);
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: MaterialApp(
          home: Scaffold(
            appBar: AppBar(
              actions: [
                NotificationBell(
                  permissionService: _FailingPermissionService(),
                ),
              ],
            ),
          ),
          routes: {
            AppRoutes.notifications: (_) => const Scaffold(body: Text('Inbox')),
          },
        ),
      ),
    );

    await tester.tap(find.byTooltip('Notifications'));
    await tester.pumpAndSettle();
    expect(find.text('Inbox'), findsOneWidget);
    expect(find.byType(SnackBar), findsNothing);
  });
}

class _FailingPermissionService extends NotificationPermissionService {
  @override
  Future<bool> shouldGuide() async =>
      throw PlatformException(code: 'unavailable');
}

class _FakePermissionService extends NotificationPermissionService {
  int openSettingsCount = 0;

  @override
  Future<bool> shouldGuide() async => true;

  @override
  Future<bool> requestAndOpenSettings() async {
    openSettingsCount++;
    return true;
  }
}

class _EmptyNotificationRepository implements NotificationRepository {
  @override
  Future<List<NotificationModel>> getNotifications() async => [];

  @override
  Future<NotificationDetail> getDetail(String id) => throw UnimplementedError();

  @override
  Future<void> deleteNotification(String id) => throw UnimplementedError();
}
