import 'package:community_emergency_sos/models/sos_user_profile.dart';
import 'package:community_emergency_sos/presentation/components/sos_user_profile_popup.dart';
import 'package:community_emergency_sos/providers/profile_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:provider/provider.dart';

class _ProfileProvider extends Mock implements ProfileProvider {}

void main() {
  // Mục đích: xác minh ViewUserProfile_CreatorPopup_OpensAndCloses với điều kiện đã đăng nhập và có hồ sơ người tạo.
  // Arrange: đã đăng nhập và có hồ sơ người tạo. Act: mở rồi đóng popup. Assert: nội dung đúng và đóng bằng X hoặc chạm ngoài.
  testWidgets('[UT135-09] ViewUserProfile_CreatorPopup_OpensAndCloses', (
    tester,
  ) async {
    final provider = _ProfileProvider();
    when(() => provider.getMapCreator('checkpoint', 'checkpoint-1')).thenAnswer(
      (_) async => const SosUserProfile(
        fullName: 'Creator',
        role: 'Supporter',
        address: 'Cần Thơ',
        status: 'Active',
        isVerified: true,
      ),
    );
    await tester.pumpWidget(
      ChangeNotifierProvider<ProfileProvider>.value(
        value: provider,
        child: MaterialApp(
          home: Scaffold(
            body: Builder(
              builder: (context) => Center(
                child: TextButton(
                  onPressed: () => SosUserProfilePopup.showMapCreator(
                    context,
                    targetType: 'checkpoint',
                    targetId: 'checkpoint-1',
                  ),
                  child: const Text('Open creator'),
                ),
              ),
            ),
          ),
        ),
      ),
    );

    verifyNever(() => provider.getMapCreator(any(), any()));
    await tester.tap(find.text('Open creator'));
    await tester.pumpAndSettle();
    expect(find.text('Creator'), findsOneWidget);
    expect(find.text('Supporter'), findsOneWidget);
    expect(find.text('Cần Thơ'), findsOneWidget);
    await tester.tap(find.byTooltip('Close user profile'));
    await tester.pumpAndSettle();
    expect(find.text('Cần Thơ'), findsNothing);

    await tester.tap(find.text('Open creator'));
    await tester.pumpAndSettle();
    await tester.tapAt(const Offset(2, 2));
    await tester.pumpAndSettle();
    expect(find.text('Cần Thơ'), findsNothing);
    verify(
      () => provider.getMapCreator('checkpoint', 'checkpoint-1'),
    ).called(2);
  });
}
