import 'package:community_emergency_sos/app/app.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('shows SOS creation failure and local sync status', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );
    final provider = Provider.of<SosProvider>(
      tester.element(find.byType(MaterialApp)),
      listen: false,
    );

    provider.triggerState = SosTriggerState.error;
    provider.errorMessage = 'Không lấy được vị trí để tạo SOS.';
    provider.notifyListeners();
    await tester.pump();
    expect(find.text('Không lấy được vị trí để tạo SOS.'), findsOneWidget);

    provider.triggerState = SosTriggerState.saved;
    provider.errorMessage = null;
    provider.isSosActive = true;
    provider.syncState = SosSyncState.pending;
    provider.notifyListeners();
    await tester.pump();
    expect(
      find.text('SOS đã lưu trên thiết bị. Đang gửi tới hệ thống.'),
      findsOneWidget,
    );
    expect(find.text('DỪNG'), findsOneWidget);

    provider.recordingErrorMessage = 'Không thể bắt đầu ghi âm.';
    provider.emergencyContactMessage = 'Đã gửi SMS tới 1 liên hệ.';
    provider.notifyListeners();
    await tester.pump();
    expect(find.text('Không thể bắt đầu ghi âm.'), findsOneWidget);
    expect(find.text('Đã gửi SMS tới 1 liên hệ.'), findsOneWidget);
  });

  testWidgets('renders the application shell', (tester) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    expect(find.text('SOS'), findsOneWidget);
    expect(find.text('Chat'), findsNothing);
    expect(find.text('Trang chủ'), findsNWidgets(2));
    expect(find.text('Hẹn giờ'), findsOneWidget);
    expect(find.text('Bản đồ'), findsOneWidget);
    expect(find.text('Profile'), findsOneWidget);
    expect(find.byKey(const ValueKey('main-page-header')), findsOneWidget);
    expect(find.byIcon(Icons.notifications_outlined), findsOneWidget);
    expect(find.text('Family'), findsNothing);
    expect(find.textContaining('Chạm để gửi SOS'), findsNothing);
    expect(find.text('SOS chưa được kích hoạt'), findsNothing);

    final sosCenter = tester.getCenter(find.text('SOS'));
    final screenHeight =
        tester.view.physicalSize.height / tester.view.devicePixelRatio;
    expect(sosCenter.dy, greaterThan(screenHeight * .55));
    final gesture = await tester.startGesture(sosCenter);
    await tester.pump(const Duration(milliseconds: 279));
    expect(find.text('Family'), findsNothing);
    await tester.pump(const Duration(milliseconds: 2));
    expect(find.text('Family'), findsOneWidget);
    expect(find.text('Medical'), findsOneWidget);

    final familyShortcut = find.byKey(
      const ValueKey('shortcut-reveal-shortcut-slot-0'),
    );
    final shortcutTransforms = find.descendant(
      of: familyShortcut,
      matching: find.byType(Transform),
    );
    final initialTransform = tester.widget<Transform>(shortcutTransforms.first);
    final initialTranslation = initialTransform.transform.storage[13].abs();

    await tester.pump(const Duration(milliseconds: 320));
    final revealedTransform = tester.widget<Transform>(
      shortcutTransforms.first,
    );
    final revealedTranslation = revealedTransform.transform.storage[13].abs();
    expect(initialTranslation, greaterThan(100));
    expect(revealedTranslation, lessThan(1));

    await gesture.up();
    await tester.pumpAndSettle();
    expect(find.text('Family'), findsNothing);
  });

  testWidgets('Add opens a page for managing four shortcut positions', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    final sosCenter = tester.getCenter(find.text('SOS'));
    final gesture = await tester.startGesture(sosCenter);
    await tester.pump(const Duration(milliseconds: 281));

    expect(find.text('Add'), findsOneWidget);
    await tester.pump(const Duration(milliseconds: 320));
    final addTargetCenter = tester.getCenter(
      find.byKey(const ValueKey('shortcut-reveal-manage-shortcuts')),
    );
    expect(addTargetCenter.dx - sosCenter.dx, greaterThan(80));
    await gesture.moveTo(addTargetCenter);
    await tester.pump(const Duration(milliseconds: 50));
    await gesture.up();
    await tester.pumpAndSettle();

    expect(find.text('SOS Shortcuts'), findsOneWidget);
    for (var index = 0; index < 4; index++) {
      expect(find.byKey(ValueKey('shortcut-slot-$index')), findsOneWidget);
    }

    await tester.tap(find.byKey(const ValueKey('delete-shortcut-0')));
    await tester.pumpAndSettle();
    expect(find.byKey(const ValueKey('add-shortcut-slot-0')), findsOneWidget);

    await tester.tap(find.byKey(const ValueKey('add-shortcut-slot-0')));
    await tester.pumpAndSettle();
    expect(find.text('Create SOS Shortcut'), findsOneWidget);
    await tester.enterText(
      find.byKey(const ValueKey('shortcut-name-field')),
      'My Shortcut',
    );
    final notifyResponders = find.byKey(
      const ValueKey('shortcut-notify-contacts'),
    );
    await tester.scrollUntilVisible(
      notifyResponders,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(notifyResponders);
    await tester.pumpAndSettle();
    final notifySafetyCircle = find.byKey(
      const ValueKey('shortcut-notify-safety-circle'),
    );
    await tester.scrollUntilVisible(
      notifySafetyCircle,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(notifySafetyCircle);
    await tester.pumpAndSettle();
    final useContactSettings = find.byKey(
      const ValueKey('shortcut-use-contact-settings'),
    );
    await tester.scrollUntilVisible(
      useContactSettings,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    expect(useContactSettings, findsOneWidget);
    final submitShortcut = find.byKey(const ValueKey('submit-shortcut-editor'));
    await tester.scrollUntilVisible(
      submitShortcut,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(submitShortcut);
    await tester.pumpAndSettle();
    expect(find.text('My Shortcut'), findsOneWidget);
    expect(find.text('Safety Circle'), findsOneWidget);

    await tester.drag(find.byType(ListView), const Offset(0, -1200));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('save-shortcut-slots')));
    await tester.pumpAndSettle();
    final provider = Provider.of<SosProvider>(
      tester.element(find.byType(MaterialApp)),
      listen: false,
    );
    expect(provider.shortcutErrorMessage, isNull);
    expect(provider.shortcuts.first?.name, 'My Shortcut');

    final updatedGesture = await tester.startGesture(
      tester.getCenter(find.text('SOS')),
    );
    await tester.pump(const Duration(milliseconds: 281));
    expect(find.text('My Shortcut'), findsOneWidget);
    await updatedGesture.up();
    await tester.pumpAndSettle();
  });
}
