import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/presentation/widgets/sos_request_details_sheet.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "parses requester contact details from the map detail response": "[UT427-01] RenderRequesterAndSOSDetail_ParsesRequesterContactDetailsFromTheMapDetailResponse_ParsesRequesterContactDetailsFromTheMapDetailResponse"
};


void main() {
  const details = SosMapDetails(
    id: 'sos-1',
    requesterName: 'Nguyen An',
    requesterPhoneNumber: '0909123456',
  );

  test(reportCaseTitle('parses requester contact details from the map detail response', reportTitles), () {
    final item = SosMapDetails.fromApiJson({
      'sosRequestId': 'sos-1',
      'requesterName': 'Nguyen An',
      'requesterPhoneNumber': '0909123456',
      'requesterAvatarUrl': 'https://example.test/avatar.jpg',
    });

    expect(item.requesterPhoneNumber, '0909123456');
    expect(item.requesterAvatarUrl, 'https://example.test/avatar.jpg');
  });

  testWidgets(reportCaseTitle('shows only the requested SOS sender details', reportTitles), (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SosRequestDetailsSheet(details: Future.value(details)),
        ),
      ),
    );
    await tester.pump();

    expect(find.text('Nguyen An'), findsOneWidget);
    expect(find.text('0909123456'), findsOneWidget);
    expect(find.text('active'), findsNothing);
    expect(find.textContaining('2026'), findsNothing);
    expect(
      find.byKey(const ValueKey('sos-request-image-fallback')),
      findsOneWidget,
    );
  });
}
