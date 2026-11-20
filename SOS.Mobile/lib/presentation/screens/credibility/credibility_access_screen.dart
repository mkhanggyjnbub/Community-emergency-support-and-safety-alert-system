import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/credibility_model.dart';
import '../../../providers/credibility_provider.dart';
import '../../components/app_page_chrome.dart';

class CredibilityAccessScreen extends StatefulWidget {
  const CredibilityAccessScreen({super.key, this.targetUserId});

  final String? targetUserId;

  @override
  State<CredibilityAccessScreen> createState() =>
      _CredibilityAccessScreenState();
}

class _CredibilityAccessScreenState extends State<CredibilityAccessScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<CredibilityProvider>().fetchAccessStatus(
        targetUserId: widget.targetUserId,
      );
    });
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Access status'),
      ),
      body: Consumer<CredibilityProvider>(
        builder: (context, provider, _) {
          final status = provider.accessStatus;
          if (provider.isAccessLoading && status == null) {
            return const Center(child: CircularProgressIndicator());
          }
          if (provider.accessErrorMessage != null && status == null) {
            return _ErrorState(
              message: provider.accessErrorMessage!,
              onRetry: () =>
                  provider.fetchAccessStatus(targetUserId: widget.targetUserId),
            );
          }
          if (status == null) {
            return const Center(
              child: Text('No access information available.'),
            );
          }

          return RefreshIndicator(
            onRefresh: () =>
                provider.fetchAccessStatus(targetUserId: widget.targetUserId),
            child: ListView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 24),
              children: [
                const AppPageIntro(
                  icon: Icons.lock_open_rounded,
                  title: 'Credibility access',
                  subtitle:
                      'Review features that are available, limited, or locked for your current credibility level.',
                ),
                const SizedBox(height: 18),
                _SummaryCard(status: status),
                const SizedBox(height: 18),
                const Text(
                  'FEATURE ACCESS',
                  style: TextStyle(
                    color: Color(0xFF64748B),
                    fontSize: 12,
                    fontWeight: FontWeight.w800,
                    letterSpacing: 1.1,
                  ),
                ),
                const SizedBox(height: 10),
                if (status.features.isEmpty)
                  const _EmptyFeatureState()
                else
                  ...status.features.map(
                    (feature) => Padding(
                      padding: const EdgeInsets.only(bottom: 10),
                      child: _FeatureCard(
                        feature: feature,
                        currentScore: status.score,
                      ),
                    ),
                  ),
              ],
            ),
          );
        },
      ),
    );
  }
}

class _SummaryCard extends StatelessWidget {
  const _SummaryCard({required this.status});

  final CredibilityAccessStatusModel status;

  @override
  Widget build(BuildContext context) {
    return Card(
      elevation: 0,
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: const BorderSide(color: Color(0xFFDDE9E5)),
      ),
      child: Padding(
        padding: const EdgeInsets.all(18),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Current access',
              style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800),
            ),
            const SizedBox(height: 16),
            LayoutBuilder(
              builder: (context, constraints) {
                final compact = constraints.maxWidth < 300;
                final width = compact
                    ? constraints.maxWidth
                    : (constraints.maxWidth - 16) / 3;
                return Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    SizedBox(
                      width: width,
                      child: _Metric(label: 'Score', value: '${status.score}'),
                    ),
                    SizedBox(
                      width: width,
                      child: _Metric(label: 'Level', value: status.level),
                    ),
                    SizedBox(
                      width: width,
                      child: _Metric(
                        label: 'Full access',
                        value: '${status.requiredScoreForFullAccess}+',
                      ),
                    ),
                  ],
                );
              },
            ),
          ],
        ),
      ),
    );
  }
}

class _Metric extends StatelessWidget {
  const _Metric({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
    decoration: BoxDecoration(
      color: const Color(0xFFF6F9F8),
      borderRadius: BorderRadius.circular(12),
    ),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          label,
          style: const TextStyle(color: Color(0xFF64748B), fontSize: 12),
        ),
        const SizedBox(height: 4),
        Text(
          value,
          maxLines: 2,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16),
        ),
      ],
    ),
  );
}

class _FeatureCard extends StatelessWidget {
  const _FeatureCard({required this.feature, required this.currentScore});

  final CredibilityFeatureAccessModel feature;
  final int currentScore;

  static const _labels = <String, String>{
    'COMMENT_CREATE': 'Create comments',
    'CHECKPOINT_WRITE': 'Create, update, or delete checkpoints',
    'DANGEROUS_ROUTE_WRITE': 'Create, update, or delete dangerous routes',
    'REPORT_CREATE': 'Submit reports',
    'SAFETY_CIRCLE_MANAGE':
        'Add/remove Safety Circle members, review requests, rename members, or enable location sharing',
    'SUPPORTER_REGISTER': 'Register as Supporter',
    'SUPPORTER_AVAILABILITY': 'Turn on Ready status',
    'SUPPORTER_ACCEPT_RESCUE': 'Accept rescue missions',
  };

  @override
  Widget build(BuildContext context) {
    final color = _modeColor(feature.accessMode);
    final reason = !feature.isAllowed && feature.requiredScore > currentScore
        ? 'Requires ${feature.requiredScore} credibility points. Current score: $currentScore.'
        : _featureMessage(feature);
    return Card(
      elevation: 0,
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: const BorderSide(color: Color(0xFFDDE9E5)),
      ),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: LayoutBuilder(
          builder: (context, constraints) {
            final compact =
                constraints.maxWidth < 340 ||
                MediaQuery.textScalerOf(context).scale(1) > 1.2;
            final details = Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Icon(
                  feature.isAllowed
                      ? Icons.check_circle_outline
                      : Icons.lock_outline,
                  color: color,
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        _labels[feature.featureCode] ??
                            feature.featureCode.toLowerCase().replaceAll(
                              '_',
                              ' ',
                            ),
                        style: const TextStyle(
                          fontWeight: FontWeight.w700,
                          fontSize: 15,
                        ),
                      ),
                      const SizedBox(height: 6),
                      Text(
                        reason,
                        style: const TextStyle(
                          color: Color(0xFF64748B),
                          height: 1.35,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            );
            final badge = _ModeBadge(
              label: _modeLabel(feature.accessMode),
              color: color,
            );
            if (compact) {
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  details,
                  const SizedBox(height: 12),
                  Align(alignment: Alignment.centerRight, child: badge),
                ],
              );
            }
            return Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(child: details),
                const SizedBox(width: 10),
                badge,
              ],
            );
          },
        ),
      ),
    );
  }

  static String _featureMessage(CredibilityFeatureAccessModel feature) {
    if (feature.message.trim().isNotEmpty) return feature.message.trim();
    return switch (_normalizedMode(feature.accessMode)) {
      'allow' => 'This feature is available.',
      'ratelimit' => 'This feature is available with a usage limit.',
      'requirereview' => 'Submissions are accepted and require review.',
      'readonly' => 'You can view information but cannot make changes.',
      _ => 'This feature is unavailable at your current credibility level.',
    };
  }

  static String _normalizedMode(String mode) =>
      mode.replaceAll(RegExp(r'[\s_-]'), '').toLowerCase();

  static Color _modeColor(String mode) => switch (_normalizedMode(mode)) {
    'allow' => const Color(0xFF15803D),
    'ratelimit' => const Color(0xFFD97706),
    'requirereview' => const Color(0xFF7E22CE),
    'readonly' => const Color(0xFF0369A1),
    _ => const Color(0xFFB42318),
  };

  static String _modeLabel(String mode) => switch (_normalizedMode(mode)) {
    'allow' => 'Available',
    'ratelimit' => 'Rate limited',
    'requirereview' => 'Review required',
    'readonly' => 'Read only',
    _ => 'Locked',
  };
}

class _ModeBadge extends StatelessWidget {
  const _ModeBadge({required this.label, required this.color});

  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 5),
    decoration: BoxDecoration(
      color: color.withValues(alpha: .1),
      borderRadius: BorderRadius.circular(999),
    ),
    child: Text(
      label,
      style: TextStyle(color: color, fontSize: 11, fontWeight: FontWeight.w800),
    ),
  );
}

class _EmptyFeatureState extends StatelessWidget {
  const _EmptyFeatureState();

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(18),
    decoration: BoxDecoration(
      color: Colors.white,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFDDE9E5)),
    ),
    child: const Text(
      'No restricted features apply to this account.',
      textAlign: TextAlign.center,
      style: TextStyle(color: Color(0xFF64748B)),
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
          const Icon(Icons.error_outline, size: 52, color: Color(0xFFB42318)),
          const SizedBox(height: 12),
          Text(message, textAlign: TextAlign.center),
          const SizedBox(height: 16),
          OutlinedButton.icon(
            onPressed: onRetry,
            icon: const Icon(Icons.refresh),
            label: const Text('Try again'),
          ),
        ],
      ),
    ),
  );
}
