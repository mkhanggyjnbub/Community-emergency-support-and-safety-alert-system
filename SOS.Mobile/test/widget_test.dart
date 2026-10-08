import 'package:community_emergency_sos/app/app.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('renders the application shell', (tester) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    expect(find.text('SOS'), findsOneWidget);
    expect(find.text('Chat'), findsNothing);
    expect(find.text('Trang chủ'), findsOneWidget);
    expect(find.text('Hẹn giờ'), findsOneWidget);
    expect(find.text('Bản đồ'), findsOneWidget);
    expect(find.text('Cài đặt'), findsOneWidget);
    expect(find.text('Family'), findsNothing);
    expect(find.textContaining('Chạm để gửi SOS'), findsNothing);
    expect(find.text('SOS chưa được kích hoạt'), findsNothing);

    final sosCenter = tester.getCenter(find.text('SOS'));
    final screenHeight =
        tester.view.physicalSize.height / tester.view.devicePixelRatio;
    expect(sosCenter.dy, greaterThan(screenHeight * .55));
    final gesture = await tester.startGesture(sosCenter);
    await tester.pump(const Duration(milliseconds: 501));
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

    await tester.pump(const Duration(milliseconds: 500));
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
    await tester.pump(const Duration(milliseconds: 501));

    expect(find.text('Add'), findsOneWidget);
    await tester.pump(const Duration(milliseconds: 500));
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
    await tester.drag(find.byType(ListView), const Offset(0, -1000));
    await tester.pumpAndSettle();
    expect(
      find.byKey(const ValueKey('shortcut-notify-contacts')),
      findsOneWidget,
    );
    expect(
      find.byKey(const ValueKey('shortcut-use-contact-settings')),
      findsOneWidget,
    );
    await tester.tap(find.byKey(const ValueKey('shortcut-notify-contacts')));
    await tester.pumpAndSettle();
    await tester.drag(find.byType(ListView), const Offset(0, -350));
    await tester.pumpAndSettle();
    expect(find.byKey(const ValueKey('shortcut-auto-record')), findsOneWidget);
    expect(
      find.byKey(const ValueKey('shortcut-share-location')),
      findsOneWidget,
    );
    await tester.drag(find.byType(ListView), const Offset(0, -400));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('submit-shortcut-editor')));
    await tester.pumpAndSettle();
    expect(find.text('My Shortcut'), findsOneWidget);

    await tester.drag(find.byType(ListView), const Offset(0, -1200));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('save-shortcut-slots')));
    await tester.pumpAndSettle();

    final updatedGesture = await tester.startGesture(
      tester.getCenter(find.text('SOS')),
    );
    await tester.pump(const Duration(milliseconds: 501));
    expect(find.text('My Shortcut'), findsOneWidget);
    await updatedGesture.up();
    await tester.pumpAndSettle();
  });
}
