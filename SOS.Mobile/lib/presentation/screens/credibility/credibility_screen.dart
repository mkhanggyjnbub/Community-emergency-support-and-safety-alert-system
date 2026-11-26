import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/credibility_model.dart';
import '../../../providers/credibility_provider.dart';
import '../penalty/penalty_screen.dart';
import '../violation_behavior/violation_behavior_screen.dart';
import 'credibility_history_screen.dart';
import 'credibility_access_screen.dart';
import 'credibility_restore_requests_screen.dart';
import 'penalty_appeal_screen.dart';
import 'supporter_performance_screen.dart';

class CredibilityScreen extends StatefulWidget {
  final String? targetUserId;

  const CredibilityScreen({super.key, this.targetUserId});

  @override
  State<CredibilityScreen> createState() => _CredibilityScreenState();
}

class _CredibilityScreenState extends State<CredibilityScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadCredibility();
    });
  }

  void _loadCredibility() {
    final provider = Provider.of<CredibilityProvider>(context, listen: false);
    provider.fetchCurrentCredibility(targetUserId: widget.targetUserId);
    provider.fetchAccessStatus(targetUserId: widget.targetUserId);
    if (widget.targetUserId == null) {
      provider.fetchCheckInStatus();
    }
  }

  Color _getStatusColor(String status) {
    switch (status.toLowerCase()) {
      case 'excellent':
        return const Color(0xFF16A34A);
      case 'good':
        return const Color(0xFF10B981);
      case 'warning':
        return const Color(0xFFEAB308);
      case 'restricted':
      case 'critical':
        return const Color(0xFFEF4444);
      case 'banned':
        return const Color(0xFFB91C1C);
      default:
        return AppPalette.primaryDark;
    }
  }

  String _getPriorityText(int score) {
    if (score >= 80) return 'High priority';
    if (score >= 50) return 'Standard';
    return 'Verification required';
  }

  Color _getPriorityColor(int score) {
    if (score >= 80) return const Color(0xFF16A34A);
    if (score >= 50) return const Color(0xFFD97706);
    return const Color(0xFFDC2626);
  }

  Color _getScoreColor(int score) {
    if (score >= 80) return const Color(0xFF10B981);
    if (score >= 50) return const Color(0xFFEAB308);
    return const Color(0xFFEF4444);
  }

  String _getCustomerHint(int score) {
    if (score >= 80) {
      return '✨ Excellent credibility! Your account receives priority matching with available rescuers when you send an SOS.';
    }
    if (score >= 50) {
      return '💡 Keep your credibility score at 80 or above so emergency requests can receive higher processing priority.';
    }
    return '⚠️ Your credibility score is low. Submit a restore request if you believe points were deducted incorrectly.';
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Community Credibility'),
        centerTitle: true,
        backgroundColor: AppPalette.headerStart,
        foregroundColor: Colors.white,
        surfaceTintColor: Colors.transparent,
      ),
      body: Consumer<CredibilityProvider>(
        builder: (context, provider, child) {
          if (provider.isLoading) {
            return const Center(child: CircularProgressIndicator());
          }

          if (provider.currentErrorMessage != null) {
            return Center(
              child: Padding(
                padding: const EdgeInsets.all(24.0),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    const Icon(
                      Icons.error_outline,
                      size: 64,
                      color: Colors.red,
                    ),
                    const SizedBox(height: 16),
                    Text(
                      provider.currentErrorMessage!,
                      textAlign: TextAlign.center,
                      style: const TextStyle(
                        fontSize: 16,
                        color: Colors.black87,
                      ),
                    ),
                    const SizedBox(height: 24),
                    ElevatedButton.icon(
                      onPressed: () => provider.fetchCurrentCredibility(
                        targetUserId: widget.targetUserId,
                      ),
                      icon: const Icon(Icons.refresh),
                      label: const Text('Try again'),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: AppPalette.primaryDark,
                        foregroundColor: Colors.white,
                      ),
                    ),
                  ],
                ),
              ),
            );
          }

          final data = provider.credibilityData;
          if (data == null) {
            return const Center(child: Text('No credibility data available.'));
          }

          final isSupporter = data.userType.toLowerCase() == 'supporter';
          final hasSupporterHistory = data.supportPoints != null;

          return RefreshIndicator(
            onRefresh: () async {
              await provider.fetchCurrentCredibility(
                targetUserId: widget.targetUserId,
              );
              if (widget.targetUserId == null) {
                await provider.fetchCheckInStatus();
              }
              await provider.fetchAccessStatus(
                targetUserId: widget.targetUserId,
              );
            },
            child: ListView(
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 24),
              children: [
                if (isSupporter)
                  _buildSupporterView(data)
                else
                  _buildCustomerView(data),
                if (hasSupporterHistory) ...[
                  const SizedBox(height: 16),
                  _buildSupportPointLifecycleView(data),
                ],
                if (widget.targetUserId == null) ...[
                  const SizedBox(height: 16),
                  _buildCheckInCard(provider),
                ],
                const SizedBox(height: 20),
                const Text(
                  'MORE',
                  style: TextStyle(
                    color: Color(0xFF64748B),
                    fontSize: 12,
                    fontWeight: FontWeight.w800,
                    letterSpacing: 1.1,
                  ),
                ),
                const SizedBox(height: 10),
                _buildActionCard(
                  icon: Icons.history,
                  iconBg: const Color(0xFFD9FAED),
                  iconColor: AppPalette.primaryDark,
                  title: 'History',
                  subtitle: 'Point changes and restore requests',
                  onTap: () {
                    Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (context) => CredibilityHistoryScreen(
                          targetUserId: widget.targetUserId,
                          includeSupportPoints:
                              hasSupporterHistory &&
                              widget.targetUserId == null,
                        ),
                      ),
                    );
                  },
                ),
                const SizedBox(height: 10),
                _buildActionCard(
                  icon: Icons.lock_open_outlined,
                  iconBg: const Color(0xFFEFF6FF),
                  iconColor: const Color(0xFF1D4ED8),
                  title: 'Access status',
                  subtitle: 'Available, limited and locked features',
                  onTap: () {
                    Navigator.push(
                      context,
                      MaterialPageRoute<void>(
                        builder: (_) => CredibilityAccessScreen(
                          targetUserId: widget.targetUserId,
                        ),
                      ),
                    );
                  },
                ),
                const SizedBox(height: 10),
                if (widget.targetUserId == null) ...[
                  _buildActionCard(
                    icon: Icons.restore_outlined,
                    iconBg: const Color(0xFFF3E8FF),
                    iconColor: const Color(0xFF7E22CE),
                    title: 'Restore requests',
                    subtitle: hasSupporterHistory
                        ? 'Credibility and Support Point requests'
                        : 'Credibility requests and review status',
                    onTap: () {
                      Navigator.push(
                        context,
                        MaterialPageRoute<void>(
                          builder: (_) => CredibilityRestoreRequestsScreen(
                            includeSupportPoints: hasSupporterHistory,
                          ),
                        ),
                      );
                    },
                  ),
                  const SizedBox(height: 10),
                ],
                if (hasSupporterHistory && widget.targetUserId == null) ...[
                  _buildActionCard(
                    icon: Icons.insights_outlined,
                    iconBg: const Color(0xFFE0F2FE),
                    iconColor: const Color(0xFF0284C7),
                    title: 'Performance',
                    subtitle: 'Tasks, completion rate and response time',
                    onTap: () {
                      Navigator.push(
                        context,
                        MaterialPageRoute<void>(
                          builder: (_) => const SupporterPerformanceScreen(),
                        ),
                      );
                    },
                  ),
                  const SizedBox(height: 10),
                ],
                _buildActionCard(
                  icon: Icons.gavel_outlined,
                  iconBg: const Color(0xFFFFF3D6),
                  iconColor: const Color(0xFFF59E0B),
                  title: 'Violations',
                  subtitle: 'Rules and severity levels',
                  onTap: () {
                    Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (context) => ViolationBehaviorScreen(
                          audience: isSupporter ? 'supporter' : 'customer',
                        ),
                      ),
                    );
                  },
                ),
                const SizedBox(height: 10),
                if (widget.targetUserId == null &&
                    provider.penaltyAppeals != null) ...[
                  _buildActionCard(
                    icon: Icons.assignment_outlined,
                    iconBg: const Color(0xFFFFF3D6),
                    iconColor: const Color(0xFF956313),
                    title: 'Penalty Appeals',
                    subtitle: 'View decisions and submit an appeal',
                    onTap: () => Navigator.push<void>(
                      context,
                      MaterialPageRoute(
                        builder: (_) => PenaltyAppealScreen(
                          repository: provider.penaltyAppeals!,
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(height: 10),
                ],
                _buildActionCard(
                  icon: Icons.policy_outlined,
                  iconBg: const Color(0xFFFFE7E7),
                  iconColor: const Color(0xFFB42318),
                  title: 'Penalties',
                  subtitle: 'Point deductions and suspensions',
                  onTap: () {
                    Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (context) => PenaltyScreen(
                          audience: isSupporter ? 'supporter' : 'customer',
                        ),
                      ),
                    );
                  },
                ),
              ],
            ),
          );
        },
      ),
    );
  }

  Widget _buildCheckInCard(CredibilityProvider provider) {
    final checkIn = provider.checkInData;
    final checked = checkIn?.checkedInToday == true;
    final streak = checkIn?.currentStreak ?? 0;
    final daysUntilReward = checkIn?.daysUntilReward ?? 7;
    final isMaximumScore = (checkIn?.credibilityScore ?? 0) >= 100;
    final completedInCycle = streak > 0 && streak % 7 == 0 ? 7 : streak % 7;
    final progress = completedInCycle / 7;

    return Card(
      elevation: 0,
      color: const Color(0xFFF0FDF4),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: const BorderSide(color: Color(0xFFBBF7D0)),
      ),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                const Icon(Icons.calendar_month, color: Color(0xFF15803D)),
                const SizedBox(width: 10),
                const Expanded(
                  child: Text(
                    'Daily check-in',
                    style: TextStyle(fontWeight: FontWeight.w800, fontSize: 15),
                  ),
                ),
                Flexible(
                  child: Text(
                    '$streak-day streak',
                    maxLines: 1,
                    textAlign: TextAlign.end,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      color: Color(0xFF15803D),
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 8),
            const Text(
              'Complete 7 days to earn 7 points plus a streak bonus.',
              style: TextStyle(color: Color(0xFF475569), fontSize: 12.5),
            ),
            if (isMaximumScore) ...[
              const SizedBox(height: 10),
              Container(
                width: double.infinity,
                padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(
                  color: const Color(0xFFDCFCE7),
                  borderRadius: BorderRadius.circular(10),
                ),
                child: const Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Icon(Icons.verified, size: 18, color: Color(0xFF15803D)),
                    SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        '100/100. Check in to keep your streak; no points will be added.',
                        style: TextStyle(
                          color: Color(0xFF166534),
                          fontSize: 12.5,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
            const SizedBox(height: 12),
            LinearProgressIndicator(
              value: progress,
              minHeight: 7,
              borderRadius: BorderRadius.circular(10),
              backgroundColor: const Color(0xFFDCFCE7),
              valueColor: const AlwaysStoppedAnimation(Color(0xFF16A34A)),
            ),
            const SizedBox(height: 12),
            if (!isMaximumScore && (checkIn?.rewardPoints ?? 0) == 0) ...[
              Text(
                '$daysUntilReward ${daysUntilReward == 1 ? 'day' : 'days'} to +${checkIn?.nextRewardPoints ?? 8} points.',
                style: const TextStyle(
                  color: Color(0xFF166534),
                  fontSize: 12.5,
                  fontWeight: FontWeight.w700,
                ),
              ),
              const SizedBox(height: 12),
            ],
            SizedBox(
              width: double.infinity,
              child: FilledButton.icon(
                onPressed: checked || provider.isCheckInLoading
                    ? null
                    : () async {
                        final success = await provider.checkIn();
                        if (!mounted || !success) return;
                        final reward = provider.checkInData?.rewardPoints ?? 0;
                        ScaffoldMessenger.of(context).showSnackBar(
                          SnackBar(
                            content: Text(
                              reward > 0
                                  ? 'Checked in. +$reward credibility points.'
                                  : (provider.checkInData?.credibilityScore ??
                                            0) >=
                                        100
                                  ? 'Checked in. Score remains 100/100.'
                                  : 'Checked in.',
                            ),
                          ),
                        );
                      },
                icon: provider.isCheckInLoading
                    ? const SizedBox.square(
                        dimension: 16,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : Icon(checked ? Icons.check_circle : Icons.touch_app),
                label: Text(checked ? 'Checked in today' : 'Check in'),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildCustomerView(CredibilityModel data) {
    final statusColor = _getStatusColor(data.credibilityStatus);
    final priorityText = _getPriorityText(data.credibilityScore);
    final priorityColor = _getPriorityColor(data.credibilityScore);
    final scoreColor = _getScoreColor(data.credibilityScore);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Card(
          elevation: 0,
          color: Colors.white,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(18),
            side: const BorderSide(color: Color(0xFFDDE9E5)),
          ),
          child: Padding(
            padding: const EdgeInsets.all(20.0),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            data.fullName,
                            style: const TextStyle(
                              fontSize: 18,
                              fontWeight: FontWeight.bold,
                              color: Color(0xFF17211E),
                            ),
                          ),
                          const SizedBox(height: 2),
                          Text(
                            data.email,
                            style: const TextStyle(
                              fontSize: 13,
                              color: Color(0xFF64748B),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(width: 8),
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 10,
                        vertical: 4,
                      ),
                      decoration: BoxDecoration(
                        color: statusColor.withAlpha(25),
                        borderRadius: BorderRadius.circular(20),
                        border: Border.all(color: statusColor),
                      ),
                      child: Text(
                        data.credibilityStatus,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(
                          color: statusColor,
                          fontWeight: FontWeight.w700,
                          fontSize: 12,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 20),
                Row(
                  children: [
                    Expanded(
                      child: _buildStatBox(
                        label: 'Credibility',
                        value: '${data.credibilityScore}',
                        valueColor: scoreColor,
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: _buildStatBox(
                        label: 'Status',
                        value: data.credibilityStatus,
                        valueColor: statusColor,
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: _buildStatBox(
                        label: 'SOS priority',
                        value: priorityText,
                        valueColor: priorityColor,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 20),
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        'Score (0 - 100)',
                        style: TextStyle(
                          fontSize: 13,
                          fontWeight: FontWeight.w600,
                          color: Color(0xFF64748B),
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Text(
                      '${data.credibilityScore} / 100',
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.bold,
                        color: scoreColor,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                ClipRRect(
                  borderRadius: BorderRadius.circular(10),
                  child: LinearProgressIndicator(
                    value: (data.credibilityScore / 100).clamp(0.0, 1.0),
                    minHeight: 10,
                    backgroundColor: const Color(0xFFE2E8F0),
                    valueColor: AlwaysStoppedAnimation<Color>(scoreColor),
                  ),
                ),
                const SizedBox(height: 16),
                Container(
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(
                    color: const Color(0xFFF8FAFC),
                    borderRadius: BorderRadius.circular(12),
                    border: Border.all(color: const Color(0xFFE2E8F0)),
                  ),
                  child: Text(
                    _getCustomerHint(data.credibilityScore),
                    style: const TextStyle(
                      fontSize: 12.5,
                      color: Color(0xFF475569),
                      height: 1.4,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildSupporterView(CredibilityModel data) {
    final statusColor = _getStatusColor(data.credibilityStatus);
    final scoreColor = _getScoreColor(data.credibilityScore);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Card(
          elevation: 0,
          color: Colors.white,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(18),
            side: const BorderSide(color: Color(0xFFDDE9E5)),
          ),
          child: Padding(
            padding: const EdgeInsets.all(20.0),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            data.fullName,
                            style: const TextStyle(
                              fontSize: 18,
                              fontWeight: FontWeight.bold,
                              color: Color(0xFF17211E),
                            ),
                          ),
                          const SizedBox(height: 2),
                          Text(
                            '${data.email} · Supporter',
                            style: const TextStyle(
                              fontSize: 13,
                              color: Color(0xFF64748B),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(width: 8),
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 10,
                        vertical: 4,
                      ),
                      decoration: BoxDecoration(
                        color: statusColor.withAlpha(25),
                        borderRadius: BorderRadius.circular(20),
                        border: Border.all(color: statusColor),
                      ),
                      child: Text(
                        data.credibilityStatus,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(
                          color: statusColor,
                          fontWeight: FontWeight.w700,
                          fontSize: 12,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 20),
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        'Credibility',
                        style: TextStyle(
                          fontSize: 13,
                          fontWeight: FontWeight.w600,
                          color: Color(0xFF64748B),
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Text(
                      '${data.credibilityScore} / 100',
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.bold,
                        color: scoreColor,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                ClipRRect(
                  borderRadius: BorderRadius.circular(10),
                  child: LinearProgressIndicator(
                    value: (data.credibilityScore / 100).clamp(0.0, 1.0),
                    minHeight: 10,
                    backgroundColor: const Color(0xFFE2E8F0),
                    valueColor: AlwaysStoppedAnimation<Color>(scoreColor),
                  ),
                ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildStatBox({
    required String label,
    required String value,
    required Color valueColor,
  }) {
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 8),
      decoration: BoxDecoration(
        color: const Color(0xFFF8FAFC),
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: const Color(0xFFE2E8F0)),
      ),
      child: Column(
        children: [
          Text(
            label,
            textAlign: TextAlign.center,
            style: const TextStyle(
              fontSize: 11,
              color: Color(0xFF64748B),
              fontWeight: FontWeight.w500,
            ),
            maxLines: 2,
          ),
          const SizedBox(height: 4),
          Text(
            value,
            textAlign: TextAlign.center,
            style: TextStyle(
              fontSize: 14,
              fontWeight: FontWeight.bold,
              color: valueColor,
            ),
            maxLines: 2,
          ),
        ],
      ),
    );
  }

  Widget _buildUnboundedPoints({
    required String label,
    required int value,
    required Color color,
    SupporterLifecycleModel? lifecycle,
  }) {
    final lifecycleStatus = lifecycle?.supporterStatus?.toLowerCase();
    final visualStatus =
        lifecycleStatus ??
        (value < 30
            ? 'demoted'
            : value < 50
            ? 'probation'
            : 'active');
    final statusColor = _supporterStatusColor(visualStatus);
    final statusBackground = _supporterStatusBackground(visualStatus);
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: const Color(0xFFF8FAFC),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: const Color(0xFFE2E8F0)),
      ),
      child: Column(
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  label,
                  style: const TextStyle(
                    fontSize: 13,
                    fontWeight: FontWeight.w600,
                    color: Color(0xFF334155),
                  ),
                ),
              ),
              const SizedBox(width: 8),
              Text(
                '$value / 100',
                style: TextStyle(
                  fontSize: 16,
                  fontWeight: FontWeight.w800,
                  color: color,
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          _buildSupportPointScale(value),
          const SizedBox(height: 10),
          const Row(
            children: [
              Expanded(
                child: _SupportPointZone(
                  range: '0–29',
                  status: 'Demoted',
                  foreground: Color(0xFFB91C1C),
                ),
              ),
              Expanded(
                child: _SupportPointZone(
                  range: '30–49',
                  status: 'Probation',
                  foreground: Color(0xFFB45309),
                ),
              ),
              Expanded(
                child: _SupportPointZone(
                  range: '50–100',
                  status: 'Active',
                  foreground: Color(0xFF15803D),
                ),
              ),
            ],
          ),
          if (lifecycle != null) ...[
            const SizedBox(height: 14),
            Align(
              alignment: Alignment.centerLeft,
              child: Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 10,
                  vertical: 6,
                ),
                decoration: BoxDecoration(
                  color: statusBackground,
                  borderRadius: BorderRadius.circular(999),
                  border: Border.all(color: statusColor.withValues(alpha: .35)),
                ),
                child: Text(
                  lifecycle.statusLabel,
                  style: TextStyle(
                    color: statusColor,
                    fontWeight: FontWeight.w800,
                  ),
                ),
              ),
            ),
            const SizedBox(height: 4),
            Align(
              alignment: Alignment.centerLeft,
              child: Text(lifecycle.statusDescription),
            ),
            if (lifecycle.cooldownUntil != null)
              Align(
                alignment: Alignment.centerLeft,
                child: Text(
                  'Reinstatement available: '
                  '${_formatLifecycleDate(lifecycle.cooldownUntil!)}',
                ),
              ),
            if (lifecycle.events.isNotEmpty) ...[
              const SizedBox(height: 12),
              const Divider(),
              const Align(
                alignment: Alignment.centerLeft,
                child: Text(
                  'Supporter lifecycle history',
                  style: TextStyle(fontWeight: FontWeight.w800),
                ),
              ),
              const SizedBox(height: 8),
              ...lifecycle.events
                  .take(5)
                  .map(
                    (event) => Padding(
                      padding: const EdgeInsets.only(bottom: 10),
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Container(
                            width: 8,
                            height: 8,
                            margin: const EdgeInsets.only(top: 5, right: 10),
                            decoration: BoxDecoration(
                              color: color,
                              shape: BoxShape.circle,
                            ),
                          ),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  _formatLifecycleEventName(event.eventType),
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w700,
                                  ),
                                ),
                                Text(event.reason),
                                Text(
                                  _formatLifecycleDate(event.effectiveAt),
                                  style: const TextStyle(
                                    fontSize: 12,
                                    color: Color(0xFF64748B),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
            ],
          ],
          const SizedBox(height: 6),
          const Align(
            alignment: Alignment.centerLeft,
            child: Text(
              'Cumulative points · Maximum 100',
              style: TextStyle(
                fontSize: 12,
                color: Color(0xFF64748B),
                height: 1.3,
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildSupportPointScale(int value) {
    final progress = (value / 100).clamp(0.0, 1.0).toDouble();
    return Column(
      children: [
        LayoutBuilder(
          builder: (context, constraints) {
            const thumbWidth = 5.0;
            final thumbLeft = (constraints.maxWidth - thumbWidth) * progress;
            return SizedBox(
              height: 22,
              child: Stack(
                clipBehavior: Clip.none,
                children: [
                  Positioned.fill(
                    top: 3,
                    bottom: 3,
                    child: Container(
                      decoration: BoxDecoration(
                        color: const Color(0xFFE2E8F0),
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(color: const Color(0xFFCBD5E1)),
                      ),
                    ),
                  ),
                  if (progress > 0)
                    Positioned(
                      left: 0,
                      top: 3,
                      bottom: 3,
                      width: constraints.maxWidth * progress,
                      child: Container(
                        decoration: BoxDecoration(
                          color: const Color(0xFF64748B),
                          borderRadius: BorderRadius.circular(999),
                        ),
                      ),
                    ),
                  for (final position in const [.3, .5])
                    Positioned(
                      left: constraints.maxWidth * position - 1,
                      top: 0,
                      bottom: 0,
                      child: Container(
                        width: 2,
                        decoration: BoxDecoration(
                          color: const Color(0xFF475569).withValues(alpha: .75),
                          borderRadius: BorderRadius.circular(999),
                        ),
                      ),
                    ),
                  Positioned(
                    left: thumbLeft,
                    top: 0,
                    bottom: 0,
                    child: Container(
                      width: thumbWidth,
                      decoration: BoxDecoration(
                        color: const Color(0xFF0F172A),
                        border: Border.all(color: Colors.white, width: 1.5),
                        borderRadius: BorderRadius.circular(999),
                        boxShadow: const [
                          BoxShadow(
                            color: Color(0x400F172A),
                            blurRadius: 4,
                            offset: Offset(0, 1),
                          ),
                        ],
                      ),
                    ),
                  ),
                ],
              ),
            );
          },
        ),
        const SizedBox(height: 3),
        const SizedBox(
          height: 20,
          child: Stack(
            children: [
              Align(alignment: Alignment.centerLeft, child: Text('0')),
              Align(alignment: Alignment(-.4, 0), child: Text('30')),
              Align(alignment: Alignment.center, child: Text('50')),
              Align(alignment: Alignment.centerRight, child: Text('100')),
            ],
          ),
        ),
      ],
    );
  }

  Color _supporterStatusColor(String status) => switch (status) {
    'demoted' => const Color(0xFF991B1B),
    'probation' || 'demotion_pending' => const Color(0xFF92400E),
    'active' => const Color(0xFF166534),
    _ => const Color(0xFF475569),
  };

  Color _supporterStatusBackground(String status) => switch (status) {
    'demoted' => const Color(0xFFFEF2F2),
    'probation' || 'demotion_pending' => const Color(0xFFFFFBEB),
    'active' => const Color(0xFFF0FDF4),
    _ => const Color(0xFFF1F5F9),
  };

  String _formatLifecycleEventName(String value) => value
      .split('_')
      .where((part) => part.isNotEmpty)
      .map((part) => '${part[0].toUpperCase()}${part.substring(1)}')
      .join(' ');

  String _formatLifecycleDate(DateTime value) {
    final local = value.toLocal();
    String twoDigits(int number) => number.toString().padLeft(2, '0');
    return '${twoDigits(local.day)}/${twoDigits(local.month)}/${local.year} '
        '${twoDigits(local.hour)}:${twoDigits(local.minute)}';
  }

  Widget _buildSupportPointLifecycleView(CredibilityModel data) => Card(
    elevation: 0,
    child: Padding(
      padding: const EdgeInsets.all(16),
      child: _buildUnboundedPoints(
        label: data.userType.toLowerCase() == 'supporter'
            ? 'Support Points'
            : 'Previous Support Points',
        value: data.supportPoints ?? 0,
        color: const Color(0xFF0284C7),
        lifecycle: data.supporterLifecycle,
      ),
    ),
  );

  Widget _buildActionCard({
    required IconData icon,
    required Color iconBg,
    required Color iconColor,
    required String title,
    required String subtitle,
    required VoidCallback onTap,
  }) {
    return Card(
      elevation: 0,
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: const BorderSide(color: Color(0xFFDDE9E5)),
      ),
      child: ListTile(
        contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
        onTap: onTap,
        leading: Container(
          width: 44,
          height: 44,
          decoration: BoxDecoration(color: iconBg, shape: BoxShape.circle),
          child: Icon(icon, color: iconColor),
        ),
        title: Text(
          title,
          style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5),
        ),
        subtitle: Padding(
          padding: const EdgeInsets.only(top: 3),
          child: Text(
            subtitle,
            style: const TextStyle(fontSize: 12, color: Color(0xFF64748B)),
          ),
        ),
        trailing: const Icon(
          Icons.chevron_right_rounded,
          color: Color(0xFF94A3B8),
        ),
      ),
    );
  }
}

class _SupportPointZone extends StatelessWidget {
  const _SupportPointZone({
    required this.range,
    required this.status,
    required this.foreground,
  });

  final String range;
  final String status;
  final Color foreground;

  @override
  Widget build(BuildContext context) => Column(
    mainAxisSize: MainAxisSize.min,
    children: [
      Text(
        range,
        maxLines: 1,
        style: TextStyle(
          color: foreground,
          fontSize: 11,
          fontWeight: FontWeight.w800,
        ),
      ),
      Text(
        status,
        maxLines: 1,
        style: TextStyle(
          color: foreground,
          fontSize: 10.5,
          fontWeight: FontWeight.w700,
        ),
      ),
    ],
  );
}
