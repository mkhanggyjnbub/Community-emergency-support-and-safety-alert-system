import 'package:community_emergency_sos/data/repositories/penalty_repository.dart';
import 'package:community_emergency_sos/models/penalty_model.dart';
import 'package:community_emergency_sos/presentation/screens/penalty/penalty_screen.dart';
import 'package:community_emergency_sos/providers/penalty_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('switches between customer, supporter, and general penalties', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(320, 700);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final repository = _FakeRepository();
    final provider = PenaltyProvider(repository);
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: const MaterialApp(home: PenaltyScreen(audience: 'customer')),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('penalty-audience-tabs')), findsOneWidget);
    expect(tester.getSize(find.text('Customer')).height, lessThan(30));
    expect(tester.getSize(find.text('Supporter')).height, lessThan(30));
    expect(tester.getSize(find.text('General')).height, lessThan(30));
    expect(tester.takeException(), isNull);
    expect(find.byKey(const Key('penalty-search')), findsNothing);
    expect(find.text('Hình phạt báo SOS giả'), findsOneWidget);
    expect(find.text('-50 credibility'), findsOneWidget);
    expect(find.text('-30 Support Points'), findsOneWidget);
    expect(repository.audiences.last, 'customer');

    await tester.tap(find.text('Supporter'));
    await tester.pumpAndSettle();

    expect(repository.audiences.last, 'supporter');

    await tester.tap(find.text('General'));
    await tester.pumpAndSettle();

    expect(repository.audiences.last, 'general');
  });
}

class _FakeRepository implements PenaltyRepository {
  final List<String?> audiences = [];

  @override
  Future<PenaltyListModel> list({
    String? search,
    String? behaviorId,
    String? audience,
  }) async {
    audiences.add(audience);
    return const PenaltyListModel(
      totalItems: 1,
      items: [
        PenaltyModel(
          penaltyId: 'penalty-1',
          behaviorId: 'behavior-1',
          behaviorCode: 'CUSTOMER_FALSE_SOS',
          behaviorName: 'Báo SOS giả',
          penaltyName: 'Hình phạt báo SOS giả',
          credibilityDeduction: 50,
          supportPointDeduction: 30,
          suspensionMinutes: 10080,
          isActive: true,
        ),
      ],
    );
  }
}
