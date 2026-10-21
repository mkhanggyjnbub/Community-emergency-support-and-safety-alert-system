import 'package:community_emergency_sos/data/repositories/violation_behavior_repository.dart';
import 'package:community_emergency_sos/models/violation_behavior_model.dart';
import 'package:community_emergency_sos/presentation/screens/violation_behavior/violation_behavior_screen.dart';
import 'package:community_emergency_sos/providers/violation_behavior_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('renders active behavior definitions as read-only cards', (
    tester,
  ) async {
    final provider = ViolationBehaviorProvider(_FakeRepository());
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: const MaterialApp(home: ViolationBehaviorScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Báo cáo SOS giả'), findsOneWidget);
    expect(find.text('FALSE_SOS_REPORT'), findsOneWidget);
    expect(find.text('Cao'), findsOneWidget);
    expect(find.byType(FloatingActionButton), findsNothing);
  });
}

class _FakeRepository implements ViolationBehaviorRepository {
  @override
  Future<ViolationBehaviorListModel> list({
    String? search,
    String? severity,
  }) async => const ViolationBehaviorListModel(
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
