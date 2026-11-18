import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/credibility_model.dart';
import '../../../providers/credibility_provider.dart';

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
      backgroundColor: const Color(0xFFF6F9F8),
      appBar: AppBar(
        title: const Text('Access status'),
        backgroundColor: const Color(0xFFF6F9F8),
        surfaceTintColor: Colors.transparent,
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
              onRetry: () => provider.fetchAccessStatus(
                targetUserId: widget.targetUserId,
              ),
            );
          }
          if (status == null) {
            return const Center(child: Text('No access information available.'));
          }

          return RefreshIndicator(
            onRefresh: () => provider.fetchAccessStatus(
              targetUserId: widget.targetUserId,
            ),
            child: ListView(
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 24),
              children: [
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
            Row(
              children: [
                Expanded(child: _Metric(label: 'Score', value: '${status.score}')),
                Expanded(child: _Metric(label: 'Level', value: status.level)),
                Expanded(
                  child: _Metric(
                    label: 'Full access',
                    value: '${status.requiredScoreForFullAccess}+',
                  ),
                ),
              ],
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
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Text(label, style: const TextStyle(color: Color(0xFF64748B), fontSize: 12)),
      const SizedBox(height: 4),
      Text(
        value,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16),
      ),
    ],
  );
}

class _FeatureCard extends StatelessWidget {
  const _FeatureCard({required this.feature, required this.currentScore});

  final CredibilityFeatureAccessModel feature;
  final int currentScore;

  static const _labels = <String, String>{
    'COMMENT_CREATE': 'Create comments',
    'CHECKPOINT_WRITE': 'Manage checkpoints',
    'DANGEROUS_ROUTE_WRITE': 'Manage dangerous routes',
    'DANGER_ZONE_WRITE': 'Manage danger zones',
    'REPORT_CREATE': 'Submit reports',
    'PUBLIC_EVIDENCE_CREATE': 'Submit public evidence',
    'PUBLIC_EVIDENCE_UPDATE': 'Update public evidence',
    'SAFETY_CIRCLE_MANAGE': 'Manage Safety Circle',
    'SUPPORTER_REGISTER': 'Register as Supporter',
    'SUPPORTER_AVAILABILITY': 'Turn on Ready status',
    'SUPPORTER_ACCEPT_RESCUE': 'Accept rescue missions',
    'SOS_TRIGGER': 'Trigger SOS',
    'SOS_CANCEL': 'Cancel SOS',
    'SOS_SHORTCUT_MANAGE': 'Manage SOS shortcuts',
    'SOS_COUNTDOWN_MANAGE': 'Manage SOS countdown',
    'EMERGENCY_CONTACT_MANAGE': 'Manage emergency contacts',
    'ACTIVE_SOS_EVIDENCE_CREATE': 'Add evidence to an active SOS',
    'CREDIBILITY_VIEW': 'View credibility',
    'CREDIBILITY_HISTORY_VIEW': 'View credibility history',
    'CREDIBILITY_CHECK_IN': 'Daily credibility check-in',
    'CREDIBILITY_RESTORE_REQUEST': 'Request credibility restoration',
    'VIOLATION_BEHAVIOR_VIEW': 'View violation behaviors',
    'PENALTY_VIEW': 'View penalties',
    'NOTIFICATION_VIEW': 'View notifications',
    'MAP_READ': 'View safety map',
    'ACTIVE_RESCUE_UPDATE': 'Update active rescue',
  };

  @override
  Widget build(BuildContext context) {
    final color = _modeColor(feature.accessMode);
    final reason = !feature.isAllowed && feature.requiredScore > currentScore
        ? 'Requires ${feature.requiredScore} credibility points. Current score: $currentScore.'
        : feature.message;
    return Card(
      elevation: 0,
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: const BorderSide(color: Color(0xFFDDE9E5)),
      ),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(feature.isAllowed ? Icons.check_circle_outline : Icons.lock_outline, color: color),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    _labels[feature.featureCode] ??
                        feature.featureCode.toLowerCase().replaceAll('_', ' '),
                    style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15),
                  ),
                  const SizedBox(height: 6),
                  Text(reason, style: const TextStyle(color: Color(0xFF64748B), height: 1.35)),
                ],
              ),
            ),
            const SizedBox(width: 8),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 5),
              decoration: BoxDecoration(
                color: color.withValues(alpha: .1),
                borderRadius: BorderRadius.circular(999),
              ),
              child: Text(
                _modeLabel(feature.accessMode),
                style: TextStyle(color: color, fontSize: 11, fontWeight: FontWeight.w800),
              ),
            ),
          ],
        ),
      ),
    );
  }

  static Color _modeColor(String mode) => switch (mode) {
    'Allow' => const Color(0xFF15803D),
    'RateLimit' => const Color(0xFFD97706),
    'RequireReview' => const Color(0xFF7E22CE),
    'ReadOnly' => const Color(0xFF0369A1),
    _ => const Color(0xFFB42318),
  };

  static String _modeLabel(String mode) => switch (mode) {
    'Allow' => 'Available',
    'RateLimit' => 'Rate limited',
    'RequireReview' => 'Review',
    'ReadOnly' => 'Read only',
    _ => 'Locked',
  };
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
