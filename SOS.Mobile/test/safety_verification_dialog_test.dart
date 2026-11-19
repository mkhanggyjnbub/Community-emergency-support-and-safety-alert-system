import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/presentation/components/safety_verification_dialog.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('shows a styled safety verification prompt after half-life', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light,
        home: Scaffold(
          body: SafetyVerificationDialog(
            targetName: 'Flooded crossing',
            targetType: 'checkpoint',
            expiresAt: DateTime.now().add(const Duration(hours: 2)),
          ),
        ),
      ),
    );

    expect(find.text('Is this warning still dangerous?'), findsOneWidget);
    expect(find.text('Flooded crossing'), findsOneWidget);
    expect(find.text('Still dangerous'), findsOneWidget);
    expect(find.text('The area is safe now'), findsOneWidget);
    expect(find.text('I am not sure'), findsOneWidget);
  });
}
