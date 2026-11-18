import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../models/penalty_model.dart';
import '../../../providers/penalty_provider.dart';

class PenaltyScreen extends StatefulWidget {
  const PenaltyScreen({super.key, required this.audience});

  final String audience;

  @override
  State<PenaltyScreen> createState() => _PenaltyScreenState();
}

class _PenaltyScreenState extends State<PenaltyScreen> {
  late String _audience;

  @override
  void initState() {
    super.initState();
    _audience = widget.audience;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<PenaltyProvider>().load(audience: _audience);
    });
  }

  void _load() {
    context.read<PenaltyProvider>().load(audience: _audience);
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Penalties')),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
            child: Column(
              children: [
                SizedBox(
                  width: double.infinity,
                  child: SegmentedButton<String>(
                    key: const Key('penalty-audience-tabs'),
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
            child: Consumer<PenaltyProvider>(
              builder: (context, provider, _) => switch (provider.status) {
                PenaltyStatus.idle || PenaltyStatus.loading => const Center(
                  child: CircularProgressIndicator(),
                ),
                PenaltyStatus.error => _ErrorState(
                  message: provider.errorMessage ?? 'Unable to load data.',
                  onRetry: _load,
                ),
                PenaltyStatus.ready =>
                  provider.items.isEmpty
                      ? const Center(child: Text('No penalties.'))
                      : RefreshIndicator(
                          onRefresh: () => provider.load(audience: _audience),
                          child: ListView.separated(
                            key: const Key('penalty-list'),
                            padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
                            itemCount: provider.items.length,
                            separatorBuilder: (_, _) =>
                                const SizedBox(height: 10),
                            itemBuilder: (_, index) =>
                                _PenaltyCard(penalty: provider.items[index]),
                          ),
                        ),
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

class _PenaltyCard extends StatelessWidget {
  const _PenaltyCard({required this.penalty});

  final PenaltyModel penalty;

  String _duration(int minutes) {
    if (minutes == 0) return 'No suspension';
    final days = minutes ~/ 1440;
    final hours = (minutes % 1440) ~/ 60;
    final remaining = minutes % 60;
    return [
      if (days > 0) '$days day${days == 1 ? '' : 's'}',
      if (hours > 0) '$hours hour${hours == 1 ? '' : 's'}',
      if (remaining > 0) '$remaining minute${remaining == 1 ? '' : 's'}',
    ].join(' ');
  }

  @override
  Widget build(BuildContext context) => Card(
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
          Text(
            penalty.penaltyName,
            style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
          ),
          const SizedBox(height: 6),
          Text(
            '${penalty.behaviorCode} — ${penalty.behaviorName}',
            style: const TextStyle(color: Color(0xFF64748B)),
          ),
          const SizedBox(height: 14),
          Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              Chip(
                avatar: const Icon(Icons.trending_down, size: 18),
                label: Text('-${penalty.credibilityDeduction} credibility'),
              ),
              if (penalty.supportPointDeduction > 0)
                Chip(
                  avatar: const Icon(
                    Icons.volunteer_activism_outlined,
                    size: 18,
                  ),
                  label: Text(
                    '-${penalty.supportPointDeduction} Support Points',
                  ),
                ),
              Chip(
                avatar: const Icon(Icons.timer_outlined, size: 18),
                label: Text(_duration(penalty.suspensionMinutes)),
              ),
            ],
          ),
        ],
      ),
    ),
  );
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
            key: const Key('retry-penalties'),
            onPressed: onRetry,
            icon: const Icon(Icons.refresh),
            label: const Text('Try again'),
          ),
        ],
      ),
    ),
  );
}
