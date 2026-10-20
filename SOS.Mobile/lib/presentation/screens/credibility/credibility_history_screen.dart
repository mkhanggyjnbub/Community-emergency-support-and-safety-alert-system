import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../../providers/credibility_provider.dart';
import 'credibility_task_screen.dart';

class CredibilityHistoryScreen extends StatefulWidget {
  final String? targetUserId;

  const CredibilityHistoryScreen({super.key, this.targetUserId});

  @override
  State<CredibilityHistoryScreen> createState() =>
      _CredibilityHistoryScreenState();
}

class _CredibilityHistoryScreenState extends State<CredibilityHistoryScreen> {
  final TextEditingController _searchController = TextEditingController();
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
      searchReason: _searchController.text.trim().isNotEmpty
          ? _searchController.text.trim()
          : null,
    );
  }

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Lịch Sử Biến Động Điểm'),
        centerTitle: true,
      ),
      body: Column(
        children: [
          // Filter Search Bar
          Padding(
            padding: const EdgeInsets.all(12.0),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: _searchController,
                    decoration: InputDecoration(
                      hintText: 'Lọc theo lý do...',
                      prefixIcon: const Icon(Icons.search),
                      border: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                      contentPadding: const EdgeInsets.symmetric(
                        horizontal: 16,
                        vertical: 12,
                      ),
                    ),
                    onSubmitted: (_) {
                      _pageNumber = 1;
                      _loadHistory();
                    },
                  ),
                ),
                const SizedBox(width: 8),
                ElevatedButton(
                  onPressed: () {
                    _pageNumber = 1;
                    _loadHistory();
                  },
                  style: ElevatedButton.styleFrom(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 16,
                      vertical: 14,
                    ),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(12),
                    ),
                  ),
                  child: const Text('Tìm'),
                ),
              ],
            ),
          ),

          // History List
          Expanded(
            child: Consumer<CredibilityProvider>(
              builder: (context, provider, child) {
                if (provider.isHistoryLoading) {
                  return const Center(child: CircularProgressIndicator());
                }

                if (provider.errorMessage != null) {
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
                            provider.errorMessage!,
                            textAlign: TextAlign.center,
                          ),
                          const SizedBox(height: 16),
                          ElevatedButton.icon(
                            onPressed: _loadHistory,
                            icon: const Icon(Icons.refresh),
                            label: const Text('Thử lại'),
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
                      'Không tìm thấy lịch sử biến động điểm nào.',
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
                                : 'Cập nhật điểm tin cậy',
                            style: const TextStyle(
                              fontWeight: FontWeight.w600,
                              fontSize: 14,
                            ),
                          ),
                          subtitle: Text(
                            '${item.createdAt.day}/${item.createdAt.month}/${item.createdAt.year} ${item.createdAt.hour}:${item.createdAt.minute.toString().padLeft(2, '0')}'
                            '${!isPositive && widget.targetUserId == null ? '\nChạm để yêu cầu khôi phục điểm' : ''}',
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
                                'Dư: ${item.balanceAfter}',
                                style: const TextStyle(
                                  fontSize: 11,
                                  color: Colors.grey,
                                ),
                              ),
                            ],
                          ),
                          onTap: !isPositive && widget.targetUserId == null
                              ? () => Navigator.of(context).push(
                                  MaterialPageRoute<void>(
                                    builder: (_) =>
                                        CredibilityTaskScreen(history: item),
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
                  onPressed: _pageNumber > 1
                      ? () {
                          setState(() {
                            _pageNumber--;
                          });
                          _loadHistory();
                        }
                      : null,
                ),
                Text(
                  'Trang $_pageNumber',
                  style: const TextStyle(fontWeight: FontWeight.bold),
                ),
                IconButton(
                  icon: const Icon(Icons.chevron_right),
                  onPressed: () {
                    setState(() {
                      _pageNumber++;
                    });
                    _loadHistory();
                  },
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
