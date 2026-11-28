import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/presentation/screens/home/home_screen.dart';
import 'package:community_emergency_sos/presentation/components/main_bottom_navigation.dart';

void main() {
  testWidgets(
    'guest home shows basic information without account navigation or providers',
    (tester) async {
      var signIn = false;
      await tester.pumpWidget(
        MaterialApp(
          theme: AppTheme.light,
          home: HomeScreen(guestMode: true, onSignIn: () => signIn = true),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('Emergency numbers'), findsOneWidget);
      expect(find.byType(MainBottomNavigation), findsNothing);
      expect(find.text('Quick actions'), findsNothing);
      await tester.tap(find.text('Sign in'));
      expect(signIn, isTrue);
    },
  );
}
