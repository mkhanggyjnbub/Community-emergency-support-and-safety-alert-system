import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../providers/supporter_performance_provider.dart';
import '../../components/app_page_chrome.dart';

class SupporterPerformanceScreen extends StatefulWidget {
  const SupporterPerformanceScreen({super.key});

  @override
  State<SupporterPerformanceScreen> createState() =>
      _SupporterPerformanceScreenState();
}

class _SupporterPerformanceScreenState
    extends State<SupporterPerformanceScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback(
      (_) => context.read<SupporterPerformanceProvider>().loadPerformance(),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Performance'),
      ),
      body: Consumer<SupporterPerformanceProvider>(
        builder: (context, provider, _) {
          if (provider.isLoading && provider.performance == null) {
            return const Center(child: CircularProgressIndicator());
          }
          if (provider.performanceErrorMessage != null &&
              provider.performance == null) {
            return Center(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(
                    provider.performanceErrorMessage!,
                    textAlign: TextAlign.center,
                  ),
                  const SizedBox(height: 12),
                  FilledButton.icon(
                    onPressed: provider.loadPerformance,
                    icon: const Icon(Icons.refresh),
                    label: const Text('Try again'),
                  ),
                ],
              ),
            );
          }
          final data = provider.performance;
          if (data == null) return const SizedBox.shrink();
          return RefreshIndicator(
            onRefresh: provider.loadPerformance,
            child: ListView(
              padding: const EdgeInsets.all(16),
              children: [
                const AppPageIntro(
                  icon: Icons.insights_rounded,
                  title: 'Support performance',
                  subtitle:
                      'Review rescue volume, completion rate and average response time.',
                ),
                const SizedBox(height: 18),
                GridView.count(
                  crossAxisCount: 2,
                  shrinkWrap: true,
                  physics: const NeverScrollableScrollPhysics(),
                  crossAxisSpacing: 12,
                  mainAxisSpacing: 12,
                  mainAxisExtent: 150,
                  children: [
                    _Metric(
                      'Assigned',
                      '${data.assignedTasks}',
                      Icons.assignment_outlined,
                    ),
                    _Metric(
                      'Completed',
                      '${data.completedTasks}',
                      Icons.task_alt_outlined,
                    ),
                    _Metric(
                      'Cancelled',
                      '${data.cancelledTasks}',
                      Icons.cancel_outlined,
                    ),
                    _Metric(
                      'Declined',
                      '${data.declinedTasks}',
                      Icons.block_outlined,
                    ),
                    _Metric(
                      'Success rate',
                      '${data.successRate.toStringAsFixed(1)}%',
                      Icons.trending_up,
                    ),
                    _Metric(
                      'Average response',
                      '${(data.averageResponseSeconds / 60).floor()}m ${(data.averageResponseSeconds % 60).floor()}s',
                      Icons.timer_outlined,
                    ),
                  ],
                ),
              ],
            ),
          );
        },
      ),
    );
  }
}

class _Metric extends StatelessWidget {
  const _Metric(this.label, this.value, this.icon);

  final String label;
  final String value;
  final IconData icon;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: Colors.white,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFDDE9E5)),
    ),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(icon, color: AppPalette.primaryDark),
        const Spacer(),
        Text(
          label,
          maxLines: 2,
          style: const TextStyle(color: Color(0xFF64748B), height: 1.2),
        ),
        const SizedBox(height: 4),
        FittedBox(
          fit: BoxFit.scaleDown,
          alignment: Alignment.centerLeft,
          child: Text(
            value,
            maxLines: 1,
            style: const TextStyle(fontSize: 22, fontWeight: FontWeight.bold),
          ),
        ),
      ],
    ),
  );
}
