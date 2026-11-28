import 'package:community_emergency_sos/models/sos_close_reason.dart';
import 'package:community_emergency_sos/presentation/components/sos_close_dialog.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('SOS close dialog returns a predefined reason', (tester) async {
    SosCloseReason? result;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => TextButton(
            onPressed: () async {
              result = await showSosCloseReasonDialog(context);
            },
            child: const Text('Stop'),
          ),
        ),
      ),
    );

    await tester.tap(find.text('Stop'));
    await tester.pumpAndSettle();
    expect(
      find.text('Are you sure you want to cancel this SOS?'),
      findsOneWidget,
    );

    await tester.tap(find.text('I activated SOS by accident'));
    await tester.tap(find.text('Cancel SOS'));
    await tester.pumpAndSettle();

    expect(result?.code, 'accidental');
    expect(result?.detail, isNull);
  });

  testWidgets('Other reason requires and returns detail', (tester) async {
    SosCloseReason? result;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => TextButton(
            onPressed: () async {
              result = await showSosCloseReasonDialog(context);
            },
            child: const Text('Stop'),
          ),
        ),
      ),
    );

    await tester.tap(find.text('Stop'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Other reason'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Cancel SOS'));
    await tester.pump();
    expect(find.text('Please enter a reason.'), findsOneWidget);

    await tester.enterText(
      find.byKey(const ValueKey('sos-close-reason-detail')),
      'A family member has arrived to help',
    );
    await tester.tap(find.text('Cancel SOS'));
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
    expect(result?.code, 'other');
    expect(result?.detail, 'A family member has arrived to help');
  });
}
