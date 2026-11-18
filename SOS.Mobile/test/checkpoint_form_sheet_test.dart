import 'package:community_emergency_sos/presentation/screens/map/checkpoint_form_sheet.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('closes the create checkpoint sheet without lifecycle errors', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => Scaffold(
            body: Center(
              child: FilledButton(
                onPressed: () => showModalBottomSheet<CreateCheckpointDraft>(
                  context: context,
                  isScrollControlled: true,
                  useSafeArea: true,
                  builder: (_) =>
                      const CreateCheckpointSheet(distanceMeters: 106),
                ),
                child: const Text('Open'),
              ),
            ),
          ),
        ),
      ),
    );

    await tester.tap(find.text('Open'));
    await tester.pumpAndSettle();
    expect(find.text('Create checkpoint'), findsOneWidget);

    await tester.ensureVisible(find.text('Cancel'));
    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();

    expect(find.text('Create checkpoint'), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets('submits the update checkpoint sheet without lifecycle errors', (
    tester,
  ) async {
    UpdateCheckpointDraft? result;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => Scaffold(
            body: Center(
              child: FilledButton(
                onPressed: () async {
                  result = await showModalBottomSheet<UpdateCheckpointDraft>(
                    context: context,
                    isScrollControlled: true,
                    useSafeArea: true,
                    builder: (_) => const UpdateCheckpointSheet(
                      initialName: 'Old name',
                      initialDescription: 'Old description',
                    ),
                  );
                },
                child: const Text('Open update'),
              ),
            ),
          ),
        ),
      ),
    );

    await tester.tap(find.text('Open update'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField).at(0), 'Updated name');
    await tester.enterText(find.byType(TextField).at(1), 'Updated description');

    await tester.ensureVisible(find.text('Submit for approval'));
    await tester.tap(find.text('Submit for approval'));
    await tester.pumpAndSettle();

    expect(result?.name, 'Updated name');
    expect(result?.description, 'Updated description');
    expect(result?.expiresAt, isNotNull);
    expect(tester.takeException(), isNull);
  });
}
