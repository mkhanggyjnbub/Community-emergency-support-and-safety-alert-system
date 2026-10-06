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

    final gesture = await tester.startGesture(
      tester.getCenter(find.text('SOS')),
    );
    await tester.pump(const Duration(milliseconds: 501));
    expect(find.text('Family'), findsOneWidget);
    expect(find.text('Medical'), findsOneWidget);

    final familyShortcut = find.byKey(const ValueKey('shortcut-reveal-Family'));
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
}
