import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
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
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Penalties'),
      ),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
            child: Column(
              children: [
                const _PageIntro(),
                const SizedBox(height: 14),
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

class _PageIntro extends StatelessWidget {
  const _PageIntro();

  @override
  Widget build(BuildContext context) => Container(
    width: double.infinity,
    padding: const EdgeInsets.all(18),
    decoration: BoxDecoration(
      gradient: const LinearGradient(
        begin: Alignment.topLeft,
        end: Alignment.bottomRight,
        colors: [AppPalette.headerStart, AppPalette.headerEnd],
      ),
      borderRadius: BorderRadius.circular(20),
      boxShadow: const [
        BoxShadow(
          color: Color(0x26315A2A),
          blurRadius: 18,
          offset: Offset(0, 8),
        ),
      ],
    ),
    child: const Row(
      children: [
        _IntroIcon(icon: Icons.gavel_rounded),
        SizedBox(width: 14),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                'Community penalties',
                style: TextStyle(
                  color: Colors.white,
                  fontSize: 18,
                  fontWeight: FontWeight.w800,
                ),
              ),
              SizedBox(height: 4),
              Text(
                'Review credibility deductions and account restrictions.',
                style: TextStyle(color: Color(0xFFEAF7E2), height: 1.35),
              ),
            ],
          ),
        ),
      ],
    ),
  );
}

class _IntroIcon extends StatelessWidget {
  const _IntroIcon({required this.icon});

  final IconData icon;

  @override
  Widget build(BuildContext context) => Container(
    width: 48,
    height: 48,
    decoration: BoxDecoration(
      color: Colors.white.withValues(alpha: 0.16),
      borderRadius: BorderRadius.circular(15),
      border: Border.all(color: Colors.white.withValues(alpha: 0.28)),
    ),
    child: Icon(icon, color: Colors.white, size: 26),
  );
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
