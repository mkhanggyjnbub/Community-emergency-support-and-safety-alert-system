import 'package:community_emergency_sos/app/app.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('renders the application shell', (tester) async {
    await tester.pumpWidget(const SosApp(enableConnectivitySync: false));

    expect(find.text('SOS'), findsOneWidget);
    expect(find.text('Chat'), findsNothing);
    expect(find.text('Home'), findsOneWidget);
    expect(find.text('Timer'), findsOneWidget);
    expect(find.text('Map'), findsOneWidget);
    expect(find.text('Profile'), findsOneWidget);
    expect(find.text('Family'), findsNothing);

    final gesture = await tester.startGesture(
      tester.getCenter(find.text('SOS')),
    );
    await tester.pump(const Duration(milliseconds: 600));
    expect(find.text('Family'), findsOneWidget);
    expect(find.text('Medical'), findsOneWidget);
    await gesture.up();
    await tester.pumpAndSettle();
    expect(find.text('Family'), findsNothing);
  });
}
