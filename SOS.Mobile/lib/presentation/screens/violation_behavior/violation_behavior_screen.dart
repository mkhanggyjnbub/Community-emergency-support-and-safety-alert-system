import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../models/violation_behavior_model.dart';
import '../../../providers/violation_behavior_provider.dart';

class ViolationBehaviorScreen extends StatefulWidget {
  const ViolationBehaviorScreen({super.key, required this.audience});

  final String audience;

  @override
  State<ViolationBehaviorScreen> createState() =>
      _ViolationBehaviorScreenState();
}

class _ViolationBehaviorScreenState extends State<ViolationBehaviorScreen> {
  late String _audience;

  @override
  void initState() {
    super.initState();
    _audience = widget.audience;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<ViolationBehaviorProvider>().load(audience: _audience);
    });
  }

  void _load() {
    context.read<ViolationBehaviorProvider>().load(audience: _audience);
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Violations')),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
            child: Column(
              children: [
                SizedBox(
                  width: double.infinity,
                  child: SegmentedButton<String>(
                    key: const Key('violation-audience-tabs'),
                    showSelectedIcon: false,
                    expandedInsets: EdgeInsets.zero,
                    style: const ButtonStyle(
                      visualDensity: VisualDensity.compact,
                      padding: WidgetStatePropertyAll(
                        EdgeInsets.symmetric(horizontal: 8, vertical: 12),
                      ),
                    ),
                    segments: const [
                      ButtonSegment(
                        value: 'customer',
                        label: _AudienceLabel('Customer'),
                      ),
                      ButtonSegment(
                        value: 'supporter',
                        label: _AudienceLabel('Supporter'),
                      ),
                      ButtonSegment(
                        value: 'general',
                        label: _AudienceLabel('General'),
                      ),
                    ],
                    selected: {_audience},
                    onSelectionChanged: (selection) {
                      setState(() => _audience = selection.first);
                      _load();
                    },
                  ),
                ),
              ],
            ),
          ),
          Expanded(
            child: Consumer<ViolationBehaviorProvider>(
              builder: (context, provider, _) {
                return switch (provider.status) {
                  ViolationBehaviorStatus.idle ||
                  ViolationBehaviorStatus.loading => const Center(
                    child: CircularProgressIndicator(),
                  ),
                  ViolationBehaviorStatus.error => _ErrorState(
                    message: provider.errorMessage ?? 'Unable to load data.',
                    onRetry: _load,
                  ),
                  ViolationBehaviorStatus.ready =>
                    provider.items.isEmpty
                        ? const _EmptyState()
                        : RefreshIndicator(
                            onRefresh: () => provider.load(audience: _audience),
                            child: ListView.separated(
                              key: const Key('violation-behavior-list'),
                              padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
                              itemCount: provider.items.length,
                              separatorBuilder: (_, _) =>
                                  const SizedBox(height: 10),
                              itemBuilder: (_, index) => _BehaviorCard(
                                behavior: provider.items[index],
                              ),
                            ),
                          ),
                };
              },
            ),
          ),
        ],
      ),
    );
  }
}

class _AudienceLabel extends StatelessWidget {
  const _AudienceLabel(this.label);

  final String label;

  @override
  Widget build(BuildContext context) => FittedBox(
    fit: BoxFit.scaleDown,
    child: Text(label, maxLines: 1, softWrap: false),
  );
}

class _BehaviorCard extends StatelessWidget {
  const _BehaviorCard({required this.behavior});

  final ViolationBehaviorModel behavior;

  @override
  Widget build(BuildContext context) {
    final color = switch (behavior.severity) {
      'low' => Colors.blueGrey,
      'medium' => Colors.blue,
      'high' => Colors.orange.shade800,
      'critical' => Colors.red.shade800,
      _ => Colors.grey,
    };
    final label = switch (behavior.severity) {
      'low' => 'Low',
      'medium' => 'Medium',
      'high' => 'High',
      'critical' => 'Critical',
      _ => behavior.severity,
    };

    return Card(
      elevation: 0,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: const BorderSide(color: Color(0xFFDDE9E5)),
      ),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Text(
                    behavior.behaviorName,
                    style: const TextStyle(
                      fontSize: 17,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                ),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 5,
                  ),
                  decoration: BoxDecoration(
                    color: color.withValues(alpha: 0.12),
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    label,
                    style: TextStyle(color: color, fontWeight: FontWeight.w700),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 6),
            Text(
              behavior.behaviorCode,
              style: const TextStyle(
                color: Color(0xFF64748B),
                fontFamily: 'monospace',
                fontWeight: FontWeight.w600,
              ),
            ),
            const SizedBox(height: 12),
            Text(behavior.description),
          ],
        ),
      ),
    );
  }
}

class _ErrorState extends StatelessWidget {
  const _ErrorState({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => Center(
    child: Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Icon(Icons.error_outline, size: 48, color: Colors.red),
          const SizedBox(height: 12),
          Text(message, textAlign: TextAlign.center),
          const SizedBox(height: 16),
          FilledButton.icon(
            key: const Key('retry-violation-behaviors'),
            onPressed: onRetry,
            icon: const Icon(Icons.refresh),
            label: const Text('Try again'),
          ),
        ],
      ),
    ),
  );
}

class _EmptyState extends StatelessWidget {
  const _EmptyState();

  @override
  Widget build(BuildContext context) => const Center(
    child: Padding(
      padding: EdgeInsets.all(24),
      child: Text('No violations found.', textAlign: TextAlign.center),
    ),
  );
}
