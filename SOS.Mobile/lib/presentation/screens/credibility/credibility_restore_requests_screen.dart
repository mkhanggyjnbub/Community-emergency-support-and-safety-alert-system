import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/credibility_model.dart';
import '../../../models/supporter_performance_model.dart';
import '../../../providers/credibility_provider.dart';
import '../../../providers/supporter_performance_provider.dart';
import 'credibility_task_screen.dart';

class CredibilityRestoreRequestsScreen extends StatefulWidget {
  const CredibilityRestoreRequestsScreen({
    super.key,
    required this.includeSupportPoints,
  });

  final bool includeSupportPoints;

  @override
  State<CredibilityRestoreRequestsScreen> createState() =>
      _CredibilityRestoreRequestsScreenState();
}

class _CredibilityRestoreRequestsScreenState
    extends State<CredibilityRestoreRequestsScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    await context.read<CredibilityProvider>().fetchCredibilityHistory(
      pageNumber: 1,
      pageSize: 100,
    );
    if (widget.includeSupportPoints && mounted) {
      await context.read<SupporterPerformanceProvider>().loadHistory(
        pageNumber: 1,
        pageSize: 100,
      );
    }
  }

  Future<void> _openCredibilityRequest(CredibilityHistoryModel item) async {
    final submitted = await Navigator.of(context).push<bool>(
      MaterialPageRoute<bool>(
        builder: (_) => CredibilityTaskScreen(history: item),
      ),
    );
    if (submitted == true && mounted) {
      await context.read<CredibilityProvider>().fetchCredibilityHistory(
        pageNumber: 1,
        pageSize: 100,
      );
    }
  }

  Future<void> _openSupportPointRequest(SupportPointHistoryModel item) async {
    final controller = TextEditingController();
    final formKey = GlobalKey<FormState>();
    final submitted = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Restore Support Points'),
        content: Form(
          key: formKey,
          child: TextFormField(
            controller: controller,
            minLines: 4,
            maxLines: 7,
            maxLength: 2000,
            decoration: const InputDecoration(
              labelText: 'Reason',
              hintText: 'Explain why this deduction should be reviewed.',
              alignLabelWithHint: true,
            ),
            validator: (value) {
              final content = value?.trim() ?? '';
              if (content.length < 10) {
                return 'The reason must contain at least 10 characters.';
              }
              return null;
            },
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () {
              if (formKey.currentState?.validate() != true) return;
              Navigator.pop(dialogContext, true);
            },
            child: const Text('Submit request'),
          ),
        ],
      ),
    );
    if (submitted != true || !mounted) {
      controller.dispose();
      return;
    }

    final success = await context
        .read<SupporterPerformanceProvider>()
        .requestRestore(item.id, controller.text);
    controller.dispose();
    if (!mounted) return;
    if (success) {
      await context.read<SupporterPerformanceProvider>().loadHistory(
        pageNumber: 1,
        pageSize: 100,
      );
    }
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? 'Restore request submitted.'
              : 'Unable to submit the restore request.',
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: widget.includeSupportPoints ? 2 : 1,
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Restore requests'),
          centerTitle: true,
          bottom: widget.includeSupportPoints
              ? const TabBar(
                  tabs: [
                    Tab(text: 'Credibility'),
                    Tab(text: 'Support points'),
                  ],
                )
              : null,
        ),
        body: TabBarView(
          children: [
            _buildCredibilityRequests(),
            if (widget.includeSupportPoints) _buildSupportPointRequests(),
          ],
        ),
      ),
    );
  }

  Widget _buildCredibilityRequests() {
    return Consumer<CredibilityProvider>(
      builder: (context, provider, _) {
        final deductions = provider.historyItems
            .where((item) => item.pointDelta < 0)
            .toList();
        if (provider.isHistoryLoading && deductions.isEmpty) {
          return const Center(child: CircularProgressIndicator());
        }
        if (provider.historyErrorMessage != null && deductions.isEmpty) {
          return _ErrorState(
            message: provider.historyErrorMessage!,
            onRetry: () =>
                provider.fetchCredibilityHistory(pageNumber: 1, pageSize: 100),
          );
        }
        return RefreshIndicator(
          onRefresh: () =>
              provider.fetchCredibilityHistory(pageNumber: 1, pageSize: 100),
          child: deductions.isEmpty
              ? const _EmptyList(
                  message: 'No Credibility deductions are available.',
                )
              : ListView.builder(
                  padding: const EdgeInsets.all(12),
                  itemCount: deductions.length,
                  itemBuilder: (context, index) {
                    final item = deductions[index];
                    final state = _RestoreState.from(
                      item.restoreRequestStatus,
                      restoredPoints: item.restoredPoints,
                    );
                    return _RestoreRequestCard(
                      reason: item.reason,
                      pointDelta: item.pointDelta,
                      balanceAfter: item.balanceAfter,
                      createdAt: item.createdAt,
                      state: state,
                      reviewNote: item.restoreReviewNote,
                      submitting: provider.isSubmittingRestore,
                      onRequest: state.canRequest
                          ? () => _openCredibilityRequest(item)
                          : null,
                    );
                  },
                ),
        );
      },
    );
  }

  Widget _buildSupportPointRequests() {
    return Consumer<SupporterPerformanceProvider>(
      builder: (context, provider, _) {
        final deductions = provider.history
            .where((item) => item.pointDelta < 0)
            .toList();
        if (provider.isLoading && deductions.isEmpty) {
          return const Center(child: CircularProgressIndicator());
        }
        if (provider.historyErrorMessage != null && deductions.isEmpty) {
          return _ErrorState(
            message: provider.historyErrorMessage!,
            onRetry: () => provider.loadHistory(pageNumber: 1, pageSize: 100),
          );
        }
        return RefreshIndicator(
          onRefresh: () => provider.loadHistory(pageNumber: 1, pageSize: 100),
          child: deductions.isEmpty
              ? const _EmptyList(
                  message: 'No Support Point deductions are available.',
                )
              : ListView.builder(
                  padding: const EdgeInsets.all(12),
                  itemCount: deductions.length,
                  itemBuilder: (context, index) {
                    final item = deductions[index];
                    final state = _RestoreState.from(item.restoreRequestStatus);
                    return _RestoreRequestCard(
                      reason: item.reason,
                      pointDelta: item.pointDelta,
                      balanceAfter: item.balanceAfter,
                      createdAt: item.createdAt,
                      state: state,
                      submitting: provider.isSubmitting,
                      onRequest: state.canRequest
                          ? () => _openSupportPointRequest(item)
                          : null,
                    );
                  },
                ),
        );
      },
    );
  }
}

class _RestoreState {
  const _RestoreState({
    required this.label,
    required this.color,
    required this.canRequest,
  });

  final String label;
  final Color color;
  final bool canRequest;

  factory _RestoreState.from(String? value, {int? restoredPoints}) {
    switch (value?.toLowerCase()) {
      case 'pending':
        return const _RestoreState(
          label: 'Pending review',
          color: Color(0xFFD97706),
          canRequest: false,
        );
      case 'approved':
        return _RestoreState(
          label: restoredPoints != null && restoredPoints > 0
              ? 'Restored +$restoredPoints'
              : 'Restored',
          color: const Color(0xFF15803D),
          canRequest: false,
        );
      case 'rejected':
        return const _RestoreState(
          label: 'Resubmit request',
          color: Color(0xFFB42318),
          canRequest: true,
        );
      default:
        return const _RestoreState(
          label: 'Request restoration',
          color: Color(0xFF334155),
          canRequest: true,
        );
    }
  }
}

class _RestoreRequestCard extends StatelessWidget {
  const _RestoreRequestCard({
    required this.reason,
    required this.pointDelta,
    required this.balanceAfter,
    required this.createdAt,
    required this.state,
    required this.submitting,
    required this.onRequest,
    this.reviewNote,
  });

  final String reason;
  final int pointDelta;
  final int balanceAfter;
  final DateTime createdAt;
  final _RestoreState state;
  final bool submitting;
  final VoidCallback? onRequest;
  final String? reviewNote;

  @override
  Widget build(BuildContext context) {
    final local = createdAt.toLocal();
    final date =
        '${local.day.toString().padLeft(2, '0')}/'
        '${local.month.toString().padLeft(2, '0')}/${local.year}';
    return Card(
      margin: const EdgeInsets.only(bottom: 10),
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Text(
                    reason,
                    style: const TextStyle(fontWeight: FontWeight.w700),
                  ),
                ),
                const SizedBox(width: 12),
                Text(
                  '$pointDelta',
                  style: const TextStyle(
                    color: Color(0xFFDC2626),
                    fontWeight: FontWeight.w800,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 6),
            Text(
              '$date · Balance $balanceAfter',
              style: const TextStyle(color: Color(0xFF64748B)),
            ),
            if (reviewNote?.trim().isNotEmpty == true) ...[
              const SizedBox(height: 8),
              Text('Review note: ${reviewNote!.trim()}'),
            ],
            const SizedBox(height: 12),
            Align(
              alignment: Alignment.centerRight,
              child: state.canRequest
                  ? OutlinedButton(
                      onPressed: submitting ? null : onRequest,
                      child: Text(state.label),
                    )
                  : Chip(
                      label: Text(state.label),
                      labelStyle: TextStyle(
                        color: state.color,
                        fontWeight: FontWeight.w700,
                      ),
                      backgroundColor: state.color.withAlpha(20),
                      side: BorderSide(color: state.color.withAlpha(90)),
                    ),
            ),
          ],
        ),
      ),
    );
  }
}

class _EmptyList extends StatelessWidget {
  const _EmptyList({required this.message});

  final String message;

  @override
  Widget build(BuildContext context) => ListView(
    physics: const AlwaysScrollableScrollPhysics(),
    children: [
      SizedBox(
        height: MediaQuery.sizeOf(context).height * 0.55,
        child: Center(child: Text(message, textAlign: TextAlign.center)),
      ),
    ],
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
          Text(message, textAlign: TextAlign.center),
          const SizedBox(height: 12),
          FilledButton.icon(
            onPressed: onRetry,
            icon: const Icon(Icons.refresh),
            label: const Text('Try again'),
          ),
        ],
      ),
    ),
  );
}
