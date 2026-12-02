import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/presentation/screens/sos/sos_countdown_timer_screen.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('UT150-C01 starts empty and creates a countdown from the plus action', (
    tester,
  ) async {
    await tester.pumpWidget(
      _testApp(const SosCountdownTimerScreen(showBottomNavigation: false)),
    );

    expect(find.byKey(const Key('create-countdown-timer')), findsOneWidget);
    expect(find.byKey(const Key('start-countdown-timer')), findsNothing);

    await tester.tap(find.byKey(const Key('create-countdown-timer')));
    await tester.pumpAndSettle();
    expect(find.text('Create countdown timer'), findsOneWidget);
    expect(find.text('Hours'), findsOneWidget);
    expect(find.text('Minutes'), findsOneWidget);
    expect(find.text('Seconds'), findsOneWidget);

    await tester.tap(find.byKey(const Key('save-countdown-duration')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('saved-countdown-duration')), findsOneWidget);
    expect(find.text('00:00:30'), findsOneWidget);
    expect(find.byKey(const Key('start-countdown-timer')), findsOneWidget);
  });

  testWidgets('UT150-C02 updates the saved countdown duration', (tester) async {
    await tester.pumpWidget(
      _testApp(
        const SosCountdownTimerScreen(
          initialSeconds: 30,
          showBottomNavigation: false,
        ),
      ),
    );

    await tester.tap(find.byKey(const Key('edit-countdown-timer')));
    await tester.pumpAndSettle();
    await tester.drag(
      find.byKey(const Key('countdown-hours-wheel')),
      const Offset(0, -44),
    );
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const Key('save-countdown-duration')));
    await tester.pumpAndSettle();
    expect(find.text('01:00:30'), findsOneWidget);
  });

  testWidgets('UT150-C03 deletes a saved countdown and returns to the empty state', (
    tester,
  ) async {
    await tester.pumpWidget(
      _testApp(
        const SosCountdownTimerScreen(
          initialSeconds: 30,
          showBottomNavigation: false,
        ),
      ),
    );

    await tester.tap(find.byKey(const Key('delete-countdown-timer')));
    await tester.pumpAndSettle();

    expect(find.text('Delete countdown timer?'), findsOneWidget);
    expect(find.text('00:00:30'), findsOneWidget);

    await tester.tap(find.byKey(const Key('confirm-delete-countdown-timer')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('create-countdown-timer')), findsOneWidget);
    expect(find.text('00:00:00'), findsOneWidget);
    expect(find.byKey(const Key('saved-countdown-duration')), findsNothing);
    expect(find.byKey(const Key('start-countdown-timer')), findsNothing);
  });

  testWidgets('UT150-C04 cancels a running countdown without triggering SOS', (
    tester,
  ) async {
    var triggerCount = 0;
    await tester.pumpWidget(
      _testApp(
        SosCountdownTimerScreen(
          initialSeconds: 3,
          showBottomNavigation: false,
          onTimerElapsed: () => triggerCount++,
        ),
      ),
    );

    await tester.tap(find.byKey(const Key('start-countdown-timer')));
    await tester.pump(const Duration(seconds: 1));
    expect(find.text('00:00:02'), findsOneWidget);

    await tester.tap(find.byKey(const Key('cancel-countdown-timer')));
    await tester.pump(const Duration(seconds: 3));

    expect(triggerCount, 0);
    expect(find.text('00:00:03'), findsOneWidget);
    expect(find.byKey(const Key('start-countdown-timer')), findsOneWidget);
  });

  testWidgets('UT150-C05 triggers SOS once when the countdown reaches zero', (
    tester,
  ) async {
    var triggerCount = 0;
    await tester.pumpWidget(
      _testApp(
        SosCountdownTimerScreen(
          initialSeconds: 1,
          showBottomNavigation: false,
          onTimerElapsed: () => triggerCount++,
        ),
      ),
    );

    await tester.tap(find.byKey(const Key('start-countdown-timer')));
    await tester.pump(const Duration(seconds: 1));
    await tester.pump();

    expect(triggerCount, 1);
    expect(find.byKey(const Key('start-countdown-timer')), findsOneWidget);
  });

  testWidgets('UT150-C06 accepts a maximum duration of exactly 24 hours', (tester) async {
    await tester.pumpWidget(
      _testApp(
        const SosCountdownTimerScreen(
          initialSeconds: 86400,
          showBottomNavigation: false,
        ),
      ),
    );

    await tester.tap(find.byKey(const Key('edit-countdown-timer')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('save-countdown-duration')));
    await tester.pumpAndSettle();

    expect(find.text('24:00:00'), findsOneWidget);
  });

  testWidgets('UT150-C08 reports a failed SOS trigger and restores the timer', (
    tester,
  ) async {
    var attempts = 0;
    await tester.pumpWidget(
      _testApp(
        SosCountdownTimerScreen(
          initialSeconds: 1,
          showBottomNavigation: false,
          onTimerElapsed: () async {
            attempts++;
            if (attempts == 1) throw StateError('SOS unavailable');
          },
        ),
      ),
    );
    final start = find.byKey(const Key('start-countdown-timer'));

    await tester.tap(start);
    await tester.pump(const Duration(seconds: 1));
    await tester.pumpAndSettle();

    expect(attempts, 1);
    expect(
      find.text('Unable to activate SOS. Please try again.'),
      findsOneWidget,
    );
    expect(find.text('00:00:01'), findsOneWidget);

    await tester.tap(start);
    await tester.pump(const Duration(seconds: 1));
    await tester.pumpAndSettle();

    expect(attempts, 2);
    expect(
      find.text('Unable to activate SOS. Please try again.'),
      findsNothing,
    );
  });

  testWidgets('UT150-C07 fits the empty timer area on a narrow phone', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    await tester.pumpWidget(
      _testApp(const SosCountdownTimerScreen(showBottomNavigation: false)),
    );

    expect(tester.takeException(), isNull);
    expect(
      find.byKey(const Key('create-countdown-timer-icon')),
      findsOneWidget,
    );
  });
}

Widget _testApp(Widget home) => MaterialApp(theme: AppTheme.light, home: home);
