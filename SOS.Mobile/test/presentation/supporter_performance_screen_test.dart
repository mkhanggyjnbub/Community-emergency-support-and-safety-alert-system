import 'package:community_emergency_sos/data/repositories/supporter_performance_repository.dart';
import 'package:community_emergency_sos/models/supporter_performance_model.dart';
import 'package:community_emergency_sos/presentation/screens/credibility/supporter_performance_screen.dart';
import 'package:community_emergency_sos/providers/supporter_performance_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('performance metrics fit on a narrow phone', (tester) async {
    tester.view.physicalSize = const Size(320, 700);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => SupporterPerformanceProvider(_PerformanceRepository()),
        child: const MaterialApp(home: SupporterPerformanceScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Average response'), findsOneWidget);
    expect(find.text('123m 45s'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}

class _PerformanceRepository implements SupporterPerformanceRepository {
  @override
  Future<SupporterPerformanceModel> getPerformance() async =>
      const SupporterPerformanceModel(
        supportPoints: 123456,
        assignedTasks: 99999,
        completedTasks: 88888,
        cancelledTasks: 77777,
        declinedTasks: 66666,
        successRate: 99.9,
        averageResponseSeconds: 7425,
      );

  @override
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) => throw UnimplementedError();

  @override
  Future<void> requestRestore(String historyId, String content) =>
      throw UnimplementedError();
}
