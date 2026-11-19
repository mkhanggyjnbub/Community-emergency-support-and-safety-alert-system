import 'package:shared_preferences/shared_preferences.dart';
import 'package:mocktail/mocktail.dart';
import 'package:community_emergency_sos/data/repositories/safety_circle_repository.dart';
import 'package:community_emergency_sos/services/live_location_sharing_service.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'dart:async';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/presentation/components/logout_action_tile.dart';

class _SafetyRepository extends Mock implements SafetyCircleRepository {}

void main() {
  test('logout location stop has a bounded remote wait', () async {
    SharedPreferences.setMockInitialValues({});
    final repository = _SafetyRepository();
    when(() => repository.stop()).thenAnswer((_) => Completer<void>().future);
    final sharing = LiveLocationSharingService(repository, LocationService());
    await sharing.stop(requestTimeout: const Duration(milliseconds: 1));
    expect(sharing.error, contains('stopped on the server'));
    verify(() => repository.stop()).called(1);
    sharing.dispose();
  });
  Future<void> mount(
    WidgetTester tester, {
    required Future<void> Function() prepare,
    required Future<void> Function() logout,
  }) => tester.pumpWidget(
    MaterialApp(
      home: Scaffold(
        body: LogoutActionTile(prepareLogout: prepare, logout: logout),
      ),
    ),
  );
  testWidgets(
    'Cancel preserves the session and confirmation uses the agreed wording',
    (tester) async {
      var prepared = 0, loggedOut = 0;
      await mount(
        tester,
        prepare: () async {
          prepared++;
        },
        logout: () async {
          loggedOut++;
        },
      );
      await tester.tap(find.text('Log out'));
      await tester.pumpAndSettle();
      expect(
        find.text('Are you sure you want to log out of your account?'),
        findsOneWidget,
      );
      await tester.tap(find.text('Cancel'));
      await tester.pumpAndSettle();
      expect(prepared, 0);
      expect(loggedOut, 0);
    },
  );
  testWidgets(
    'location cleanup failure does not prevent authentication logout',
    (tester) async {
      var loggedOut = 0;
      await mount(
        tester,
        prepare: () async {
          throw StateError('cleanup failed');
        },
        logout: () async {
          loggedOut++;
        },
      );
      await tester.tap(find.text('Log out'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(FilledButton, 'Log out'));
      await tester.pumpAndSettle();
      expect(loggedOut, 1);
      expect(tester.takeException(), isNull);
    },
  );
  testWidgets('pending logout shows progress and ignores repeated taps', (
    tester,
  ) async {
    final pending = Completer<void>();
    var loggedOut = 0;
    await mount(
      tester,
      prepare: () async {},
      logout: () {
        loggedOut++;
        return pending.future;
      },
    );
    await tester.tap(find.text('Log out'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Log out'));
    await tester.pumpAndSettle();
    expect(find.text('Logging out...'), findsOneWidget);
    await tester.tap(
      find.byKey(const ValueKey('profile-logout-tile')),
      warnIfMissed: false,
    );
    await tester.pump();
    expect(loggedOut, 1);
    pending.complete();
    await tester.pumpAndSettle();
    expect(find.text('Logging out...'), findsNothing);
  });
  testWidgets('logout cleanup error offers retry instead of claiming success', (
    tester,
  ) async {
    await mount(
      tester,
      prepare: () async {},
      logout: () async {
        throw StateError('local storage unavailable');
      },
    );
    await tester.tap(find.text('Log out'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Log out'));
    await tester.pumpAndSettle();
    expect(
      find.text('Could not finish logging out. Please try again.'),
      findsOneWidget,
    );
    expect(find.text('Logging out...'), findsNothing);
  });
}
