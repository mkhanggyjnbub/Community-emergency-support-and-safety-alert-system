import 'package:community_emergency_sos/models/sos_user_profile.dart';
import 'package:community_emergency_sos/presentation/components/sos_user_profile_popup.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  for (final status in ['Active', 'Inactive', 'Suspended']) {
    testWidgets('keeps database text and displays $status without overflow', (
      tester,
    ) async {
      tester.view.physicalSize = const Size(390, 844);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: Center(
              child: SizedBox(
                width: 312,
                child: SosUserProfileCard(
                  profile: SosUserProfile(
                    fullName: 'Nguyễn Minh Ánh',
                    address: 'Phường Tân Phú, Quận 7',
                    role: 'Supporter',
                    status: status,
                    isVerified: status == 'Active',
                  ),
                ),
              ),
            ),
          ),
        ),
      );
      expect(find.text('Nguyễn Minh Ánh'), findsOneWidget);
      expect(find.text('Phường Tân Phú, Quận 7'), findsOneWidget);
      expect(find.text('● $status'), findsOneWidget);
      expect(
        find.text(status == 'Active' ? '✓ Verified' : '✕ Not verified'),
        findsOneWidget,
      );
      expect(tester.takeException(), isNull);
    });
  }
}
