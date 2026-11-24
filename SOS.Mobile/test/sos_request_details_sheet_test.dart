import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/presentation/widgets/sos_request_details_sheet.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  final base = ActiveSosMapItem(
    id: 'sos-1',
    requesterUserId: 'user-1',
    requesterName: 'Nguyen An',
    requesterPhoneNumber: '0909123456',
    latitude: 10.77,
    longitude: 106.7,
    locationCapturedAt: DateTime.utc(2026, 11, 24),
    dangerLevel: 'high',
    status: 'active',
    triggeredAt: DateTime.utc(2026, 11, 24),
  );

  test('parses requester contact details from the active SOS response', () {
    final item = ActiveSosMapItem.fromApiJson({
      'sosRequestId': 'sos-1',
      'requesterUserId': 'user-1',
      'requesterName': 'Nguyen An',
      'requesterPhoneNumber': '0909123456',
      'requesterAvatarUrl': 'https://example.test/avatar.jpg',
      'latitude': 10.77,
      'longitude': 106.7,
      'locationCapturedAt': '2026-11-24T08:00:00Z',
      'dangerLevel': 'high',
      'status': 'active',
      'triggeredAt': '2026-11-24T08:00:00Z',
    });

    expect(item.requesterPhoneNumber, '0909123456');
    expect(item.requesterAvatarUrl, 'https://example.test/avatar.jpg');
  });

  testWidgets('shows only the requested SOS sender details', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(body: SosRequestDetailsSheet(request: base)),
      ),
    );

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
