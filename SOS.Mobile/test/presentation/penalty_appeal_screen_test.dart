import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/penalty_appeal_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/penalty_appeal_screen.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets(
    'submitting an account penalty appeal shows the scheduled suspension',
    (tester) async {
      final repository = _Appeals();
      await tester.pumpWidget(
        MaterialApp(home: PenaltyAppealScreen(repository: repository)),
      );
      await tester.pumpAndSettle();
      await tester.tap(find.text('Harassment'));
      await tester.pumpAndSettle();

      final field = find.byType(TextFormField);
      final submit = find.text('Submit appeal');
      await tester.ensureVisible(field);
      await tester.enterText(field, 'Please review the penalty again.');
      await tester.ensureVisible(submit);
      await tester.tap(submit);
      await tester.pumpAndSettle();

      expect(repository.submittedReason, 'Please review the penalty again.');
      expect(find.text('Appeal status: pending'), findsOneWidget);
      expect(
        find.text(
          'The suspension takes effect on its start date if the appeal is still pending.',
        ),
        findsOneWidget,
      );
      expect(submit, findsNothing);
    },
  );
}

class _Appeals implements PenaltyAppealRepository {
  String? submittedReason;

  Map<String, dynamic> get _item => {
    'violationRecordId': 'decision-1',
    'violation': 'Harassment',
    'status': submittedReason == null ? 'available' : 'pending',
    'scope': 'account',
    'canAppeal': submittedReason == null,
  };

  @override
  Future<PenaltyAppealPageModel> getPenaltyAppeals(int page) async =>
      PenaltyAppealPageModel.fromJson({
        'items': [_item],
        'totalItems': 1,
        'pageSize': 20,
      });

  @override
  Future<PenaltyAppealModel> getPenaltyAppeal(String id) async =>
      PenaltyAppealModel(_item);

  @override
  Future<PenaltyAppealModel> submitPenaltyAppeal(
    String id,
    String reason,
  ) async {
    submittedReason = reason;
    return PenaltyAppealModel(_item);
  }
}
