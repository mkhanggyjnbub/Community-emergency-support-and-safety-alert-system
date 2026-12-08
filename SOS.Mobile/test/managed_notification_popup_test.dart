import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/presentation/components/managed_notification_popup.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "managed popup accepts emergency and SOS lifecycle notifications": "[UT421-01] OpenTheManagedNotificationPopup_EmergencyAndSOSLifecycleNotifications_AcceptsEmergencyAndSOSLifecycleNotifications"
};


void main() {
  NotificationModel notification(String type) => NotificationModel(
    id: 'notification-$type',
    title: 'Community update',
    summary: 'Scheduled content',
    type: type,
    createdAt: DateTime.utc(2026, 11, 3, 5, 30),
    isRead: false,
    senderName: 'Administrator',
    senderRole: 'Administrator',
  );

  test(reportCaseTitle('managed popup accepts emergency and SOS lifecycle notifications', reportTitles), () {
    expect(shouldShowManagedNotificationPopup(notification('normal')), isFalse);
    expect(
      shouldShowManagedNotificationPopup(notification('emergency')),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(notification('sos_alert')),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(notification('support_assignment')),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(notification('safety_circle_request')),
      isFalse,
    );
    expect(
      shouldShowManagedNotificationPopup(notification('rescue_accepted')),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(notification('rescue_cancelled')),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(
        notification('additional_rescue_accepted'),
      ),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(notification('sos_cancelled')),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(notification('sos_safe')),
      isTrue,
    );
    expect(
      shouldShowManagedNotificationPopup(
        notification('supporter_lifecycle_changed'),
      ),
      isTrue,
    );
  });

  testWidgets(reportCaseTitle('emergency notification opens a mobile dialog', reportTitles), (tester) async {
    late BuildContext context;
    var acknowledged = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (value) {
            context = value;
            return const Scaffold();
          },
        ),
      ),
    );

    final shown = showManagedNotificationPopup(
      context,
      notification('emergency'),
      onAcknowledge: () async => acknowledged = true,
    );
    await tester.pumpAndSettle();

    expect(find.text('Community update'), findsOneWidget);
    expect(find.textContaining('Alert time:'), findsOneWidget);
    await tester.tap(find.text('Acknowledge'));
    await tester.pumpAndSettle();
    await shown;
    expect(acknowledged, isTrue);
  });
}
