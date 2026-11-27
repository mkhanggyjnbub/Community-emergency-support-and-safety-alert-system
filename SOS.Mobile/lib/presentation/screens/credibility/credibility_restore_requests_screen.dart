import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/credibility_model.dart';
import '../../../models/supporter_performance_model.dart';
import '../../../providers/credibility_provider.dart';
import '../../../providers/supporter_performance_provider.dart';
import 'credibility_task_screen.dart';

class CredibilityRestoreRequestsScreen extends StatefulWidget {
  const CredibilityRestoreRequestsScreen({
    super.key,
    required this.includeSupportPoints,
    this.initialSupportPoints = false,
  });

  final bool includeSupportPoints;
  final bool initialSupportPoints;

  @override
  State<CredibilityRestoreRequestsScreen> createState() =>
      _CredibilityRestoreRequestsScreenState();
}

class _CredibilityRestoreRequestsScreenState
    extends State<CredibilityRestoreRequestsScreen> {
  static const int _pageSize = 10;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    await context.read<CredibilityProvider>().fetchCredibilityHistory(
      pageNumber: 1,
      pageSize: _pageSize,
    );
    if (widget.includeSupportPoints && mounted) {
      await context.read<SupporterPerformanceProvider>().loadHistory(
        pageNumber: 1,
        pageSize: _pageSize,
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
        pageNumber: context.read<CredibilityProvider>().historyPageNumber,
        pageSize: _pageSize,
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
        pageNumber: context
            .read<SupporterPerformanceProvider>()
            .historyPageNumber,
        pageSize: _pageSize,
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
      initialIndex: widget.includeSupportPoints && widget.initialSupportPoints
          ? 1
          : 0,
      child: Scaffold(
        appBar: AppBar(
          flexibleSpace: const AppHeaderBackground(),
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
            .where(
              (item) => item.pointDelta < 0 && item.penaltyAppealId == null,
            )
            .toList();
        Widget content;
        if (provider.isHistoryLoading && deductions.isEmpty) {
          content = const Center(child: CircularProgressIndicator());
        } else if (provider.historyErrorMessage != null && deductions.isEmpty) {
          content = _ErrorState(
            message: provider.historyErrorMessage!,
            onRetry: () => provider.fetchCredibilityHistory(
              pageNumber: provider.historyPageNumber,
              pageSize: _pageSize,
            ),
          );
        } else {
          content = RefreshIndicator(
            onRefresh: () => provider.fetchCredibilityHistory(
              pageNumber: provider.historyPageNumber,
              pageSize: _pageSize,
            ),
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
        }
        return Column(
          children: [
            Expanded(child: content),
            _PaginationFooter(
              keyPrefix: 'credibility-restore',
              pageNumber: provider.historyPageNumber,
              totalPages: provider.historyTotalPages,
              loading: provider.isHistoryLoading,
              onPrevious: () => provider.fetchCredibilityHistory(
                pageNumber: provider.historyPageNumber - 1,
                pageSize: _pageSize,
              ),
              onNext: () => provider.fetchCredibilityHistory(
                pageNumber: provider.historyPageNumber + 1,
                pageSize: _pageSize,
              ),
            ),
          ],
        );
      },
    );
  }

  Widget _buildSupportPointRequests() {
    return Consumer<SupporterPerformanceProvider>(
      builder: (context, provider, _) {
        final deductions = provider.history
            .where(
              (item) => item.pointDelta < 0 && item.penaltyAppealId == null,
            )
            .toList();
        Widget content;
        if (provider.isLoading && deductions.isEmpty) {
          content = const Center(child: CircularProgressIndicator());
        } else if (provider.historyErrorMessage != null && deductions.isEmpty) {
          content = _ErrorState(
            message: provider.historyErrorMessage!,
            onRetry: () => provider.loadHistory(
              pageNumber: provider.historyPageNumber,
              pageSize: _pageSize,
            ),
          );
        } else {
          content = RefreshIndicator(
            onRefresh: () => provider.loadHistory(
              pageNumber: provider.historyPageNumber,
              pageSize: _pageSize,
            ),
            child: deductions.isEmpty
                ? const _EmptyList(
                    message: 'No Support Point deductions are available.',
                  )
                : ListView.builder(
                    padding: const EdgeInsets.all(12),
                    itemCount: deductions.length,
                    itemBuilder: (context, index) {
                      final item = deductions[index];
                      final state = _RestoreState.from(
                        item.restoreRequestStatus,
                      );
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
        }
        return Column(
          children: [
            Expanded(child: content),
            _PaginationFooter(
              keyPrefix: 'support-point-restore',
              pageNumber: provider.historyPageNumber,
              totalPages: provider.historyTotalPages,
              loading: provider.isLoading,
              onPrevious: () => provider.loadHistory(
                pageNumber: provider.historyPageNumber - 1,
                pageSize: _pageSize,
              ),
              onNext: () => provider.loadHistory(
                pageNumber: provider.historyPageNumber + 1,
                pageSize: _pageSize,
              ),
            ),
          ],
        );
      },
    );
  }
}

class _PaginationFooter extends StatelessWidget {
  const _PaginationFooter({
    required this.keyPrefix,
    required this.pageNumber,
    required this.totalPages,
    required this.loading,
    required this.onPrevious,
    required this.onNext,
  });

  final String keyPrefix;
  final int pageNumber;
  final int totalPages;
  final bool loading;
  final VoidCallback onPrevious;
  final VoidCallback onNext;

  @override
  Widget build(BuildContext context) {
    final safeTotalPages = totalPages < 1 ? 1 : totalPages;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
      decoration: BoxDecoration(
        color: Colors.grey.shade100,
        border: Border(top: BorderSide(color: Colors.grey.shade300)),
      ),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          IconButton(
            key: Key('$keyPrefix-previous'),
            tooltip: 'Previous page',
            icon: const Icon(Icons.chevron_left),
            onPressed: pageNumber > 1 && !loading ? onPrevious : null,
          ),
          Text(
            'Page $pageNumber / $safeTotalPages',
            style: const TextStyle(fontWeight: FontWeight.bold),
          ),
          IconButton(
            key: Key('$keyPrefix-next'),
            tooltip: 'Next page',
            icon: const Icon(Icons.chevron_right),
            onPressed: pageNumber < safeTotalPages && !loading ? onNext : null,
          ),
        ],
      ),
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
