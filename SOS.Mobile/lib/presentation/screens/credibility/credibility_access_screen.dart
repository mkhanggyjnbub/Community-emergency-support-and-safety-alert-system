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

          final limited = status.features
              .where(
                (feature) =>
                    feature.isAllowed &&
                    (_normalizedMode(feature.accessMode) != 'allow' ||
                        feature.maxUsage != null ||
                        feature.requiresReview),
              )
              .toList(growable: false);
          final locked = status.features
              .where((feature) => !feature.isAllowed)
              .toList(growable: false);
          final hasFullAccess =
              status.features.isNotEmpty && limited.isEmpty && locked.isEmpty;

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
                _JourneyCard(status: status),
                const SizedBox(height: 16),
                if (hasFullAccess)
                  _FullAccessCard(featureCount: status.features.length)
                else ...[
                  if (limited.isNotEmpty) ...[
                    _GroupHeading(
                      title: 'Available with conditions',
                      subtitle:
                          'Usage limits and moderation rules for your current level.',
                      count: limited.length,
                    ),
                    const SizedBox(height: 10),
                    ...limited.map(
                      (feature) => Padding(
                        padding: const EdgeInsets.only(bottom: 10),
                        child: _FeatureCard(
                          feature: feature,
                          currentScore: status.score,
                        ),
                      ),
                    ),
                  ],
                  if (locked.isNotEmpty) ...[
                    if (limited.isNotEmpty) const SizedBox(height: 8),
                    _GroupHeading(
                      title: 'Locked at this level',
                      subtitle:
                          'Improve your credibility score to unlock these actions.',
                      count: locked.length,
                    ),
                    const SizedBox(height: 10),
                    ...locked.map(
                      (feature) => Padding(
                        padding: const EdgeInsets.only(bottom: 10),
                        child: _FeatureCard(
                          feature: feature,
                          currentScore: status.score,
                        ),
                      ),
                    ),
                  ],
                ],
                if (status.features.isEmpty) ...[
                  const SizedBox(height: 10),
                  const _EmptyFeatureState(),
                ],
                const SizedBox(height: 6),
                const _AlwaysAvailableCard(),
              ],
            ),
          );
        },
      ),
    );
  }
}

class _JourneyCard extends StatelessWidget {
  const _JourneyCard({required this.status});

  final CredibilityAccessStatusModel status;

  @override
  Widget build(BuildContext context) {
    final required = status.requiredScoreForFullAccess;
    final difference = required - status.score;
    final milestoneMessage = difference > 0
        ? '$difference ${difference == 1 ? 'point' : 'points'} to full feature access'
        : difference == 0
        ? 'Full access threshold reached'
        : '${difference.abs()}-point buffer before restrictions may apply';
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
            Wrap(
              spacing: 16,
              runSpacing: 8,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                Text(
                  '${status.score}',
                  style: const TextStyle(
                    color: Color(0xFF263D1B),
                    fontSize: 40,
                    height: 1,
                    fontWeight: FontWeight.w800,
                  ),
                ),
                Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      status.level,
                      style: const TextStyle(
                        color: Color(0xFF92400E),
                        fontWeight: FontWeight.w800,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      milestoneMessage,
                      style: const TextStyle(
                        color: Color(0xFF64748B),
                        fontSize: 12,
                      ),
                    ),
                  ],
                ),
              ],
            ),
            const SizedBox(height: 22),
            ClipRRect(
              borderRadius: BorderRadius.circular(999),
              child: LinearProgressIndicator(
                key: const ValueKey('credibility-access-score-bar'),
                minHeight: 10,
                value: (status.score.clamp(0, 100)) / 100,
                color: const Color(0xFF6F8C38),
                backgroundColor: const Color(0xFFDDE5D7),
              ),
            ),
            const SizedBox(height: 8),
            const Row(
              children: [
                Expanded(child: _ScoreMark(score: '0', label: 'Critical')),
                Expanded(child: _ScoreMark(score: '20', label: 'Restricted')),
                Expanded(child: _ScoreMark(score: '50', label: 'Warning')),
                Expanded(child: _ScoreMark(score: '80', label: 'Good')),
                Expanded(child: _ScoreMark(score: '90', label: 'Excellent')),
              ],
            ),
            const SizedBox(height: 18),
            _Milestone(
              range: '0-19',
              title: 'Safety access',
              detail: 'Emergency and recovery features remain available.',
              active: status.score < 20,
            ),
            const SizedBox(height: 8),
            _Milestone(
              range: '20-49',
              title: 'Restricted',
              detail: 'Low quotas, review, and no Supporter actions.',
              active: status.score >= 20 && status.score < 50,
            ),
            const SizedBox(height: 8),
            _Milestone(
              range: '50-79',
              title: 'Warning',
              detail: 'Supporter access returns with moderate quotas and review.',
              active: status.score >= 50 && status.score < 80,
            ),
            const SizedBox(height: 8),
            _Milestone(
              range: '80-${required - 1}',
              title: 'Good',
              detail: 'Light quotas or review apply to selected actions.',
              active: status.score >= 80 && status.score < required,
            ),
            const SizedBox(height: 8),
            _Milestone(
              range: '$required+',
              title: 'Full feature access',
              detail: 'Standard community actions are available.',
              active: status.score >= required,
            ),
          ],
        ),
      ),
    );
  }
}

String _normalizedMode(String mode) =>
    mode.replaceAll(RegExp(r'[\s_-]'), '').toLowerCase();

class _ScoreMark extends StatelessWidget {
  const _ScoreMark({required this.score, required this.label});

  final String score;
  final String label;

  @override
  Widget build(BuildContext context) => Column(
    children: [
      Text(
        score,
        style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w800),
      ),
      const SizedBox(height: 2),
      Text(
        label,
        maxLines: 2,
        textAlign: TextAlign.center,
        overflow: TextOverflow.ellipsis,
        style: const TextStyle(color: Color(0xFF64748B), fontSize: 9),
      ),
    ],
  );
}

class _Milestone extends StatelessWidget {
  const _Milestone({
    required this.range,
    required this.title,
    required this.detail,
    required this.active,
  });

  final String range;
  final String title;
  final String detail;
  final bool active;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(12),
    decoration: BoxDecoration(
      color: active ? const Color(0xFFFFF4D8) : const Color(0xFFF6F9F8),
      borderRadius: BorderRadius.circular(12),
      border: active ? Border.all(color: const Color(0xFFD29B38)) : null,
    ),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SizedBox(
          width: 48,
          child: Text(
            range,
            style: TextStyle(
              color: active
                  ? const Color(0xFF92400E)
                  : const Color(0xFF648228),
              fontSize: 11,
              fontWeight: FontWeight.w800,
            ),
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(title, style: const TextStyle(fontWeight: FontWeight.w700)),
              const SizedBox(height: 3),
              Text(
                detail,
                style: const TextStyle(
                  color: Color(0xFF64748B),
                  fontSize: 12,
                  height: 1.35,
                ),
              ),
            ],
          ),
        ),
        if (active) ...[
          const SizedBox(width: 8),
          const Icon(Icons.my_location, size: 18, color: Color(0xFF92400E)),
        ],
      ],
    ),
  );
}

class _GroupHeading extends StatelessWidget {
  const _GroupHeading({
    required this.title,
    required this.subtitle,
    required this.count,
  });

  final String title;
  final String subtitle;
  final int count;

  @override
  Widget build(BuildContext context) => Row(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              title,
              style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800),
            ),
            const SizedBox(height: 3),
            Text(
              subtitle,
              style: const TextStyle(color: Color(0xFF64748B), fontSize: 12),
            ),
          ],
        ),
      ),
      const SizedBox(width: 10),
      Text(
        '$count ${count == 1 ? 'feature' : 'features'}',
        style: const TextStyle(
          color: Color(0xFF64748B),
          fontSize: 11,
          fontWeight: FontWeight.w700,
        ),
      ),
    ],
  );
}

class _FullAccessCard extends StatelessWidget {
  const _FullAccessCard({required this.featureCount});

  final int featureCount;

  @override
  Widget build(BuildContext context) => Container(
    key: const ValueKey('credibility-full-access'),
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: const Color(0xFFECFCCB),
      borderRadius: BorderRadius.circular(16),
    ),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Icon(Icons.verified_outlined, color: Color(0xFF3F6212)),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text(
                'All feature actions are available',
                style: TextStyle(
                  color: Color(0xFF365314),
                  fontWeight: FontWeight.w800,
                ),
              ),
              const SizedBox(height: 4),
              Text(
                '$featureCount credibility-aware actions currently have standard access.',
                style: const TextStyle(
                  color: Color(0xFF4D672A),
                  fontSize: 12,
                ),
              ),
            ],
          ),
        ),
      ],
    ),
  );
}

class _AlwaysAvailableCard extends StatelessWidget {
  const _AlwaysAvailableCard();

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(14),
    decoration: BoxDecoration(
      color: const Color(0xFFF2F5ED),
      borderRadius: BorderRadius.circular(14),
    ),
    child: const Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(Icons.shield_outlined, color: Color(0xFF648228)),
        SizedBox(width: 10),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                'Always available for safety',
                style: TextStyle(fontWeight: FontWeight.w800),
              ),
              SizedBox(height: 4),
              Text(
                'SOS, emergency contacts, map viewing, notifications, active rescue updates, and credibility recovery are not blocked by credibility level.',
                style: TextStyle(
                  color: Color(0xFF64748B),
                  fontSize: 12,
                  height: 1.35,
                ),
              ),
            ],
          ),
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
    'COMMENT_UPDATE': 'Update comments',
    'CHECKPOINT_CREATE': 'Create checkpoints',
    'CHECKPOINT_UPDATE': 'Update published checkpoints',
    'CHECKPOINT_DELETE': 'Delete checkpoints',
    'DANGEROUS_ROUTE_CREATE': 'Create dangerous routes',
    'DANGEROUS_ROUTE_UPDATE': 'Update published dangerous routes',
    'DANGEROUS_ROUTE_DELETE': 'Delete dangerous routes',
    'REPORT_CREATE': 'Submit reports',
    'SAFETY_CIRCLE_MANAGE':
        'Add/remove Safety Circle members, review requests, rename members, or enable location sharing',
    'SUPPORTER_REGISTER': 'Register as Supporter',
    'SUPPORTER_READY': 'Turn on Ready status',
    'RESCUE_ACCEPT': 'Accept rescue missions',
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
                      if (feature.maxUsage != null &&
                          feature.windowMinutes != null) ...[
                        const SizedBox(height: 6),
                        Text(
                          _quotaMessage(feature, context),
                          style: const TextStyle(
                            color: Color(0xFF92400E),
                            fontWeight: FontWeight.w600,
                            height: 1.35,
                          ),
                        ),
                      ],
                      if (feature.requiresReview) ...[
                        const SizedBox(height: 6),
                        const Text(
                          'Pending moderator review before publication.',
                          style: TextStyle(
                            color: Color(0xFF7E22CE),
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                      ],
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
      'limit' || 'ratelimit' => 'This feature is available with a usage limit.',
      'review' || 'requirereview' => 'Submissions are accepted and require review.',
      'limitreview' => 'This feature has a usage limit and requires review.',
      'readonly' => 'You can view information but cannot make changes.',
      _ => 'This feature is unavailable at your current credibility level.',
    };
  }

  static Color _modeColor(String mode) => switch (_normalizedMode(mode)) {
    'allow' => const Color(0xFF15803D),
    'limit' || 'ratelimit' => const Color(0xFFD97706),
    'review' || 'requirereview' || 'limitreview' => const Color(0xFF7E22CE),
    'readonly' => const Color(0xFF0369A1),
    _ => const Color(0xFFB42318),
  };

  static String _modeLabel(String mode) => switch (_normalizedMode(mode)) {
    'allow' => 'Available',
    'limit' || 'ratelimit' => 'Limited',
    'review' || 'requirereview' => 'Review required',
    'limitreview' => 'Limited + review',
    'readonly' => 'Read only',
    _ => 'Locked',
  };

  static String _quotaMessage(
    CredibilityFeatureAccessModel feature,
    BuildContext context,
  ) {
    final maximum = feature.maxUsage!;
    final remaining = feature.remainingUsage;
    final used = remaining == null ? null : (maximum - remaining).clamp(0, maximum);
    final usage = used == null
        ? 'Quota: $maximum per rolling ${feature.windowMinutes} minutes.'
        : 'Used $used; $remaining remaining of $maximum.';
    final localReset = feature.resetAt?.toLocal();
    final reset = localReset == null
        ? ''
        : ' Resets ${MaterialLocalizations.of(context).formatMediumDate(localReset)} '
              '${MaterialLocalizations.of(context).formatTimeOfDay(TimeOfDay.fromDateTime(localReset))}.';
    return '$usage$reset';
  }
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
