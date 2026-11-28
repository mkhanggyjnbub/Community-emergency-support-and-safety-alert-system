import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/presentation/screens/notification/notification_screen.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets(
    'shows compact notifications and loads five more near the list end',
    (tester) async {
      tester.view.physicalSize = const Size(800, 900);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);

      final repository = _Notifications(16);
      final provider = NotificationProvider(repository);
      addTearDown(provider.dispose);

      await _pumpScreen(tester, provider);

      expect(find.byKey(const Key('notification-notification-9')), findsOne);
      expect(
        find.byKey(const Key('notification-notification-10')),
        findsNothing,
      );
      expect(find.text('Summary 0'), findsNothing);
      expect(
        find.text('From: Dispatcher (Dispatcher)\n03/11/2026 05:30'),
        findsNWidgets(10),
      );
      await tester.tap(find.text('Title 0'));
      await tester.pumpAndSettle();
      expect(find.text('Full content'), findsOne);
      await tester.tap(find.text('Close'));
      await tester.pumpAndSettle();

      await tester.drag(
        find.byKey(const Key('notification-list')),
        const Offset(0, -700),
      );
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Loading more notifications...'), findsOne);
      await tester.pumpAndSettle();
      await tester.scrollUntilVisible(
        find.byKey(const Key('notification-notification-14')),
        300,
        scrollable: find.byType(Scrollable).first,
      );

      expect(find.byKey(const Key('notification-notification-10')), findsOne);
      expect(find.byKey(const Key('notification-notification-14')), findsOne);
      expect(
        find.byKey(const Key('notification-notification-15')),
        findsNothing,
      );

      await tester.drag(
        find.byKey(const Key('notification-list')),
        const Offset(0, -700),
      );
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Loading more notifications...'), findsOne);
      await tester.pumpAndSettle();
      await tester.scrollUntilVisible(
        find.byKey(const Key('notification-notification-15')),
        300,
        scrollable: find.byType(Scrollable).first,
      );

      expect(find.byKey(const Key('notification-notification-15')), findsOne);
      await tester.scrollUntilVisible(
        find.text('All notifications loaded'),
        200,
        scrollable: find.byType(Scrollable).first,
      );
      expect(find.text('All notifications loaded'), findsOne);
    },
  );

  testWidgets('opening the screen again resets the list to ten items', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(800, 900);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final provider = NotificationProvider(_Notifications(16));
    addTearDown(provider.dispose);
    await _pumpScreen(tester, provider);
    await tester.drag(
      find.byKey(const Key('notification-list')),
      const Offset(0, -700),
    );
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('notification-notification-10')), findsOne);

    await tester.pumpWidget(const MaterialApp(home: SizedBox.shrink()));
    await tester.pumpAndSettle();
    await _pumpScreen(tester, provider);

    expect(find.byKey(const Key('notification-notification-10')), findsNothing);
  });
}

Future<void> _pumpScreen(
  WidgetTester tester,
  NotificationProvider provider,
) async {
  await tester.pumpWidget(
    ChangeNotifierProvider.value(
      value: provider,
      child: const MaterialApp(home: NotificationScreen()),
    ),
  );
  await tester.pumpAndSettle();
}

class _Notifications implements NotificationRepository {
  _Notifications(int count)
    : notifications = List.generate(
        count,
        (index) => NotificationModel(
          id: 'notification-$index',
          title: 'Title $index',
          summary: 'Summary $index',
          type: 'general',
          createdAt: DateTime(2026, 11, 3, 5, 30),
          isRead: false,
          senderName: 'Dispatcher',
          senderRole: 'Dispatcher',
        ),
      );

  final List<NotificationModel> notifications;

  @override
  Future<void> deleteNotification(String id) async {}

  @override
  Future<NotificationDetail> getDetail(String id) async => NotificationDetail(
    title: 'Detail',
    content: 'Full content',
    createdAt: DateTime(2026, 11, 3, 5, 30),
    type: 'general',
    isExpired: false,
  );

  @override
  Future<List<NotificationModel>> getNotifications() async => notifications;
}
