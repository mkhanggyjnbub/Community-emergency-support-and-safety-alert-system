import 'package:community_emergency_sos/data/repositories/violation_behavior_repository.dart';
import 'package:community_emergency_sos/models/violation_behavior_model.dart';
import 'package:community_emergency_sos/presentation/screens/violation_behavior/violation_behavior_screen.dart';
import 'package:community_emergency_sos/providers/violation_behavior_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('renders active behavior definitions as read-only cards', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(320, 700);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final repository = _FakeRepository();
    final provider = ViolationBehaviorProvider(repository);
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: const MaterialApp(
          home: ViolationBehaviorScreen(audience: 'customer'),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Báo cáo SOS giả'), findsOneWidget);
    expect(find.text('FALSE_SOS_REPORT'), findsOneWidget);
    expect(find.text('High'), findsOneWidget);
    expect(find.byKey(const Key('violation-audience-tabs')), findsOneWidget);
    expect(tester.getSize(find.text('Customer')).height, lessThan(30));
    expect(tester.getSize(find.text('Supporter')).height, lessThan(30));
    expect(tester.getSize(find.text('General')).height, lessThan(30));
    expect(tester.takeException(), isNull);
    expect(find.byKey(const Key('violation-search')), findsNothing);
    expect(find.byKey(const Key('violation-severity')), findsNothing);
    expect(repository.audiences.last, 'customer');

    await tester.tap(find.text('Supporter'));
    await tester.pumpAndSettle();

    expect(repository.audiences.last, 'supporter');

    await tester.tap(find.text('General'));
    await tester.pumpAndSettle();

    expect(repository.audiences.last, 'general');
    expect(find.byType(FloatingActionButton), findsNothing);
  });
}

class _FakeRepository implements ViolationBehaviorRepository {
  final List<String?> audiences = [];

  @override
  Future<ViolationBehaviorListModel> list({
    String? search,
    String? severity,
    String? audience,
  }) async {
    audiences.add(audience);
    return const ViolationBehaviorListModel(
      totalItems: 1,
      items: [
        ViolationBehaviorModel(
          behaviorId: 'behavior-1',
          behaviorCode: 'FALSE_SOS_REPORT',
          behaviorName: 'Báo cáo SOS giả',
          description: 'Cố ý tạo yêu cầu SOS không có thật.',
          severity: 'high',
          isActive: true,
        ),
      ],
    );
  }
}
