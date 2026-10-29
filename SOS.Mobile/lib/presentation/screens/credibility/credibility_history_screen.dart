import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../../models/supporter_performance_model.dart';
import '../../../providers/credibility_provider.dart';
import '../../../providers/supporter_performance_provider.dart';
import 'credibility_task_screen.dart';

class CredibilityHistoryScreen extends StatefulWidget {
  final String? targetUserId;
  final bool includeSupportPoints;

  const CredibilityHistoryScreen({
    super.key,
    this.targetUserId,
    this.includeSupportPoints = false,
  });

  @override
  State<CredibilityHistoryScreen> createState() =>
      _CredibilityHistoryScreenState();
}

class _SupportPointHistoryTab extends StatefulWidget {
  const _SupportPointHistoryTab();

  @override
  State<_SupportPointHistoryTab> createState() =>
      _SupportPointHistoryTabState();
}

class _SupportPointHistoryTabState extends State<_SupportPointHistoryTab>
    with AutomaticKeepAliveClientMixin {
  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback(
      (_) => context.read<SupporterPerformanceProvider>().loadHistory(),
    );
  }

  Future<void> _requestRestore(SupportPointHistoryModel item) async {
    final controller = TextEditingController();
    final submitted = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Restore Support Points'),
        content: TextField(
          controller: controller,
          minLines: 4,
          maxLines: 7,
          maxLength: 2000,
          decoration: const InputDecoration(
            labelText: 'Request reason',
            hintText: 'Enter at least 10 characters',
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () {
              if (controller.text.trim().length < 10) return;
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
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? 'Support Point restore request submitted.'
              : 'Unable to submit the request. Please try again.',
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    return Consumer<SupporterPerformanceProvider>(
      builder: (context, provider, _) {
        return Column(
          children: [
            Expanded(child: _buildHistoryContent(provider)),
            _buildPagination(provider),
          ],
        );
      },
    );
  }

  Widget _buildHistoryContent(SupporterPerformanceProvider provider) {
    if (provider.isLoading && provider.history.isEmpty) {
      return const Center(child: CircularProgressIndicator());
    }
    if (provider.historyErrorMessage != null && provider.history.isEmpty) {
      return Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(provider.historyErrorMessage!, textAlign: TextAlign.center),
            const SizedBox(height: 12),
            FilledButton.icon(
              onPressed: provider.loadHistory,
              icon: const Icon(Icons.refresh),
              label: const Text('Try again'),
            ),
          ],
        ),
      );
    }
    if (provider.history.isEmpty) {
      return const Center(child: Text('No Support Point history found.'));
    }
    return RefreshIndicator(
      onRefresh: () =>
          provider.loadHistory(pageNumber: provider.historyPageNumber),
      child: ListView.builder(
        padding: const EdgeInsets.all(12),
        itemCount: provider.history.length,
        itemBuilder: (context, index) {
          final item = provider.history[index];
          final positive = item.pointDelta >= 0;
          return Card(
            margin: const EdgeInsets.only(bottom: 8),
            child: ListTile(
              title: Text(item.reason),
              subtitle: Text(
                '${item.createdAt.day}/${item.createdAt.month}/${item.createdAt.year} · Balance ${item.balanceAfter}',
              ),
              trailing: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  Text(
                    '${positive ? '+' : ''}${item.pointDelta}',
                    style: TextStyle(
                      fontWeight: FontWeight.bold,
                      color: positive ? Colors.green : Colors.red,
                    ),
                  ),
                  if (!positive)
                    SizedBox(
                      height: 28,
                      child: TextButton(
                        onPressed:
                            item.restoreRequestStatus == 'pending' ||
                                provider.isSubmitting
                            ? null
                            : () => _requestRestore(item),
                        child: Text(
                          item.restoreRequestStatus == 'pending'
                              ? 'Pending'
                              : 'Restore',
                        ),
                      ),
                    ),
                ],
              ),
            ),
          );
        },
      ),
    );
  }

  Widget _buildPagination(SupporterPerformanceProvider provider) {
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
            icon: const Icon(Icons.chevron_left),
            onPressed: provider.historyPageNumber > 1 && !provider.isLoading
                ? () => provider.loadHistory(
                    pageNumber: provider.historyPageNumber - 1,
                  )
                : null,
          ),
          Text(
            'Page ${provider.historyPageNumber} / ${provider.historyTotalPages}',
            style: const TextStyle(fontWeight: FontWeight.bold),
          ),
          IconButton(
            icon: const Icon(Icons.chevron_right),
            onPressed:
                provider.historyPageNumber < provider.historyTotalPages &&
                    !provider.isLoading
                ? () => provider.loadHistory(
                    pageNumber: provider.historyPageNumber + 1,
                  )
                : null,
          ),
        ],
      ),
    );
  }
}

class _CredibilityHistoryScreenState extends State<CredibilityHistoryScreen> {
  int _pageNumber = 1;
  final int _pageSize = 10;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadHistory();
    });
  }

  void _loadHistory() {
    Provider.of<CredibilityProvider>(
      context,
      listen: false,
    ).fetchCredibilityHistory(
      targetUserId: widget.targetUserId,
      pageNumber: _pageNumber,
      pageSize: _pageSize,
    );
  }

  @override
  Widget build(BuildContext context) {
    final credibilityProvider = context.watch<CredibilityProvider>();
    return DefaultTabController(
      length: widget.includeSupportPoints ? 2 : 1,
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Point History'),
          centerTitle: true,
          bottom: widget.includeSupportPoints
              ? const TabBar(
                  tabs: [
                    Tab(text: 'Credibility'),
                    Tab(text: 'Support Points'),
                  ],
                )
              : null,
        ),
        body: TabBarView(
          children: [
            Column(
              children: [
                // History List
                Expanded(
                  child: Consumer<CredibilityProvider>(
                    builder: (context, provider, child) {
                      if (provider.isHistoryLoading) {
                        return const Center(child: CircularProgressIndicator());
                      }

                      if (provider.historyErrorMessage != null) {
                        return Center(
                          child: Padding(
                            padding: const EdgeInsets.all(24.0),
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                const Icon(
                                  Icons.error_outline,
                                  size: 48,
                                  color: Colors.red,
                                ),
                                const SizedBox(height: 12),
                                Text(
                                  provider.historyErrorMessage!,
                                  textAlign: TextAlign.center,
                                ),
                                const SizedBox(height: 16),
                                ElevatedButton.icon(
                                  onPressed: _loadHistory,
                                  icon: const Icon(Icons.refresh),
                                  label: const Text('Try again'),
                                ),
                              ],
                            ),
                          ),
                        );
                      }

                      final items = provider.historyItems;
                      if (items.isEmpty) {
                        return const Center(
                          child: Text(
                            'No credibility history found.',
                            style: TextStyle(color: Colors.grey),
                          ),
                        );
                      }

                      return RefreshIndicator(
                        onRefresh: () async => _loadHistory(),
                        child: ListView.builder(
                          padding: const EdgeInsets.symmetric(
                            horizontal: 12,
                            vertical: 8,
                          ),
                          itemCount: items.length,
                          itemBuilder: (context, index) {
                            final item = items[index];
                            final isPositive = item.pointDelta >= 0;

                            return Card(
                              margin: const EdgeInsets.only(bottom: 8),
                              elevation: 1,
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(12),
                              ),
                              child: ListTile(
                                leading: CircleAvatar(
                                  backgroundColor: isPositive
                                      ? Colors.green.shade100
                                      : Colors.red.shade100,
                                  child: Icon(
                                    isPositive ? Icons.add : Icons.remove,
                                    color: isPositive
                                        ? Colors.green.shade800
                                        : Colors.red.shade800,
                                  ),
                                ),
                                title: Text(
                                  item.reason.isNotEmpty
                                      ? item.reason
                                      : 'Credibility update',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w600,
                                    fontSize: 14,
                                  ),
                                ),
                                subtitle: Text(
                                  '${item.createdAt.day}/${item.createdAt.month}/${item.createdAt.year} ${item.createdAt.hour}:${item.createdAt.minute.toString().padLeft(2, '0')}'
                                  '${!isPositive && widget.targetUserId == null ? '\nTap to request point restoration' : ''}',
                                  style: const TextStyle(fontSize: 12),
                                ),
                                isThreeLine:
                                    !isPositive && widget.targetUserId == null,
                                trailing: Column(
                                  mainAxisAlignment: MainAxisAlignment.center,
                                  crossAxisAlignment: CrossAxisAlignment.end,
                                  children: [
                                    Text(
                                      '${isPositive ? "+" : ""}${item.pointDelta}',
                                      style: TextStyle(
                                        fontSize: 16,
                                        fontWeight: FontWeight.bold,
                                        color: isPositive
                                            ? Colors.green.shade700
                                            : Colors.red.shade700,
                                      ),
                                    ),
                                    Text(
                                      'Balance: ${item.balanceAfter}',
                                      style: const TextStyle(
                                        fontSize: 11,
                                        color: Colors.grey,
                                      ),
                                    ),
                                  ],
                                ),
                                onTap:
                                    !isPositive && widget.targetUserId == null
                                    ? () => Navigator.of(context).push(
                                        MaterialPageRoute<void>(
                                          builder: (_) => CredibilityTaskScreen(
                                            history: item,
                                          ),
                                        ),
                                      )
                                    : null,
                              ),
                            );
                          },
                        ),
                      );
                    },
                  ),
                ),

                // Simple Pagination Footer
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 16,
                    vertical: 8,
                  ),
                  decoration: BoxDecoration(
                    color: Colors.grey.shade100,
                    border: Border(
                      top: BorderSide(color: Colors.grey.shade300),
                    ),
                  ),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      IconButton(
                        icon: const Icon(Icons.chevron_left),
                        onPressed:
                            credibilityProvider.historyPageNumber > 1 &&
                                !credibilityProvider.isHistoryLoading
                            ? () {
                                setState(() {
                                  _pageNumber =
                                      credibilityProvider.historyPageNumber - 1;
                                });
                                _loadHistory();
                              }
                            : null,
                      ),
                      Text(
                        'Page ${credibilityProvider.historyPageNumber} / ${credibilityProvider.historyTotalPages}',
                        style: const TextStyle(fontWeight: FontWeight.bold),
                      ),
                      IconButton(
                        icon: const Icon(Icons.chevron_right),
                        onPressed:
                            !credibilityProvider.isHistoryLoading &&
                                credibilityProvider.historyPageNumber <
                                    credibilityProvider.historyTotalPages
                            ? () {
                                setState(() {
                                  _pageNumber =
                                      credibilityProvider.historyPageNumber + 1;
                                });
                                _loadHistory();
                              }
                            : null,
                      ),
                    ],
                  ),
                ),
              ],
            ),
            if (widget.includeSupportPoints) const _SupportPointHistoryTab(),
          ],
        ),
      ),
    );
  }
}
