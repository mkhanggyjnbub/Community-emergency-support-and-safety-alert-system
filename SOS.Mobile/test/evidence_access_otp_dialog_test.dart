import 'package:community_emergency_sos/presentation/components/evidence_access_otp_dialog.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets(
    'OTP dialog validates input and disposes without lifecycle errors',
    (tester) async {
      String? result;
      await tester.pumpWidget(
        MaterialApp(
          home: Builder(
            builder: (context) => Scaffold(
              body: FilledButton(
                onPressed: () async {
                  result = await showEvidenceAccessOtpDialog(
                    context,
                    reason: 'Review incident evidence',
                    issuedOtp: '654321',
                  );
                },
                child: const Text('Open'),
              ),
            ),
          ),
        ),
      );

      await tester.tap(find.text('Open'));
      await tester.pumpAndSettle();
      expect(find.text('654321'), findsOneWidget);
      expect(find.text('Reason: Review incident evidence'), findsOneWidget);

      await tester.enterText(find.byType(TextField), '123');
      await tester.tap(find.text('Confirm'));
      await tester.pump();
      expect(find.text('Enter the complete 6-digit code.'), findsOneWidget);

      await tester.enterText(find.byType(TextField), '654321');
      await tester.tap(find.text('Confirm'));
      await tester.pumpAndSettle();

      expect(result, '654321');
      expect(tester.takeException(), isNull);
    },
  );
}
