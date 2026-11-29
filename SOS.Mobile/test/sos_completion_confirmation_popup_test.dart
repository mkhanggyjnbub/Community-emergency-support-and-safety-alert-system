import 'dart:async';

import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/presentation/components/sos_completion_confirmation_popup.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

Future<BuildContext> mountHost(WidgetTester tester) async {
  late BuildContext context;
  await tester.pumpWidget(
    MaterialApp(
      home: Builder(
        builder: (value) {
          context = value;
          return const Scaffold(body: Text('SOS tracking'));
        },
      ),
    ),
  );
  return context;
}

SosCompletionConfirmation confirmation({
  Duration remaining = const Duration(seconds: 5),
  String status = 'pending',
}) {
  final now = DateTime.now().toUtc();
  return SosCompletionConfirmation(
    id: 'confirmation-1',
    initiatedByRescueRequestId: 'rescue-1',
    attemptNumber: 1,
    status: status,
    startedAt: now.subtract(const Duration(minutes: 4)),
    expiresAt: now.add(remaining),
  );
}

void main() {
  test('supports the SOS requester flow for Customer and Supporter', () {
    expect(isSupportedSosRequesterRole('Customer'), isTrue);
    expect(isSupportedSosRequesterRole('Supporter'), isTrue);
  });

  test('normalizes role text and rejects non-user roles', () {
    expect(isSupportedSosRequesterRole(' supporter '), isTrue);
    expect(isSupportedSosRequesterRole('Dispatcher'), isFalse);
    expect(isSupportedSosRequesterRole(null), isFalse);
  });

  testWidgets('expired or answered confirmations do not open a dialog', (
    tester,
  ) async {
    final context = await mountHost(tester);
    for (final value in [
      confirmation(remaining: const Duration(seconds: -1)),
      confirmation(status: 'confirmed'),
    ]) {
      await showSosCompletionConfirmationPopup(
        context,
        value,
        onConfirmed: () async => fail('Must not confirm automatically'),
        onNeedsMoreSupport: (_, _, _) async => fail('Must not continue'),
      );
      await tester.pumpAndSettle();
      expect(find.byType(AlertDialog), findsNothing);
    }
  });

  for (final continueForm in [false, true]) {
    testWidgets('expiry closes the dialog with continue form $continueForm', (
      tester,
    ) async {
      final context = await mountHost(tester);
      var decisions = 0;
      final shown = showSosCompletionConfirmationPopup(
        context,
        confirmation(),
        onConfirmed: () async => decisions++,
        onNeedsMoreSupport: (_, _, _) async => decisions++,
      );
      await tester.pumpAndSettle();
      if (continueForm) {
        await tester.tap(find.text('I still need support'));
        await tester.pumpAndSettle();
        expect(find.text('Continue SOS'), findsOneWidget);
      }
      await tester.pump(const Duration(seconds: 6));
      await tester.pumpAndSettle();
      await shown;
      expect(find.byType(AlertDialog), findsNothing);
      expect(find.text('SOS tracking'), findsOneWidget);
      expect(decisions, 0);
    });
  }

  testWidgets('fractional seconds stay visible until the deadline', (
    tester,
  ) async {
    final context = await mountHost(tester);
    final shown = showSosCompletionConfirmationPopup(
      context,
      confirmation(remaining: const Duration(milliseconds: 2500)),
      onConfirmed: () async {},
      onNeedsMoreSupport: (_, _, _) async {},
    );
    await tester.pump();
    expect(find.text('00:03'), findsOneWidget);
    await tester.pump(const Duration(seconds: 2));
    expect(find.byType(AlertDialog), findsOneWidget);
    await tester.pump(const Duration(seconds: 1));
    await tester.pumpAndSettle();
    await shown;
    expect(find.byType(AlertDialog), findsNothing);
  });

  for (final fails in [false, true]) {
    testWidgets(
      'late request result after expiry is harmless: failure $fails',
      (tester) async {
        final context = await mountHost(tester);
        final response = Completer<void>();
        var submissions = 0;
        final shown = showSosCompletionConfirmationPopup(
          context,
          confirmation(),
          onConfirmed: () {
            submissions++;
            return response.future;
          },
          onNeedsMoreSupport: (_, _, _) async {},
        );
        await tester.pumpAndSettle();
        final confirm = tester
            .widget<FilledButton>(
              find.widgetWithText(FilledButton, 'I received support'),
            )
            .onPressed!;
        await tester.tap(find.text('I received support'));
        await tester.pump();
        expect(submissions, 1);
        await tester.pump(const Duration(seconds: 6));
        // The route can still be mounted during its closing animation.
        if (fails) {
          response.completeError(Exception('Confirmation expired'));
        } else {
          response.complete();
        }
        confirm();
        await tester.pumpAndSettle();
        await shown;
        expect(find.byType(AlertDialog), findsNothing);
        expect(find.text('SOS tracking'), findsOneWidget);
        expect(submissions, 1);
        expect(tester.takeException(), isNull);
      },
    );
  }

  testWidgets('expiry leaves another dialog above the confirmation open', (
    tester,
  ) async {
    final context = await mountHost(tester);
    final shown = showSosCompletionConfirmationPopup(
      context,
      confirmation(),
      onConfirmed: () async {},
      onNeedsMoreSupport: (_, _, _) async {},
    );
    await tester.pumpAndSettle();
    final other = showDialog<void>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Another notification'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog),
            child: const Text('Close'),
          ),
        ],
      ),
    );
    await tester.pumpAndSettle();
    await tester.pump(const Duration(seconds: 6));
    await tester.pumpAndSettle();
    await shown;
    expect(find.text('Another notification'), findsOneWidget);
    expect(find.byType(AlertDialog, skipOffstage: false), findsOneWidget);
    await tester.tap(find.text('Close'));
    await tester.pumpAndSettle();
    await other;
    expect(find.text('SOS tracking'), findsOneWidget);
  });
}
