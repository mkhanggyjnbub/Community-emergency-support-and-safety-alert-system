import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/violation_behavior_model.dart';
import '../../../providers/violation_behavior_provider.dart';

class ViolationBehaviorScreen extends StatefulWidget {
  const ViolationBehaviorScreen({super.key});

  @override
  State<ViolationBehaviorScreen> createState() =>
      _ViolationBehaviorScreenState();
}

class _ViolationBehaviorScreenState extends State<ViolationBehaviorScreen> {
  final _searchController = TextEditingController();
  String? _severity;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<ViolationBehaviorProvider>().load();
    });
  }

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  void _applyFilters() {
    context.read<ViolationBehaviorProvider>().load(
      search: _searchController.text,
      severity: _severity,
    );
  }

  void _resetFilters() {
    _searchController.clear();
    setState(() => _severity = null);
    context.read<ViolationBehaviorProvider>().load();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Quy định hành vi vi phạm')),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
            child: Column(
              children: [
                TextField(
                  key: const Key('violation-search'),
                  controller: _searchController,
                  textInputAction: TextInputAction.search,
                  onSubmitted: (_) => _applyFilters(),
                  decoration: InputDecoration(
                    labelText: 'Tìm kiếm hành vi',
                    hintText: 'Nhập mã, tên hoặc nội dung mô tả',
                    prefixIcon: const Icon(Icons.search),
                    suffixIcon: IconButton(
                      tooltip: 'Tìm kiếm',
                      onPressed: _applyFilters,
                      icon: const Icon(Icons.arrow_forward),
                    ),
                    border: OutlineInputBorder(
                      borderRadius: BorderRadius.circular(14),
                    ),
                  ),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: DropdownButtonFormField<String>(
                        key: const Key('violation-severity'),
                        initialValue: _severity,
                        decoration: InputDecoration(
                          labelText: 'Mức độ',
                          border: OutlineInputBorder(
                            borderRadius: BorderRadius.circular(14),
                          ),
                        ),
                        items: const [
                          DropdownMenuItem(value: null, child: Text('Tất cả')),
                          DropdownMenuItem(value: 'low', child: Text('Thấp')),
                          DropdownMenuItem(
                            value: 'medium',
                            child: Text('Trung bình'),
                          ),
                          DropdownMenuItem(value: 'high', child: Text('Cao')),
                          DropdownMenuItem(
                            value: 'critical',
                            child: Text('Nghiêm trọng'),
                          ),
                        ],
                        onChanged: (value) {
                          setState(() => _severity = value);
                          _applyFilters();
                        },
                      ),
                    ),
                    const SizedBox(width: 8),
                    IconButton.outlined(
                      tooltip: 'Đặt lại bộ lọc',
                      onPressed: _resetFilters,
                      icon: const Icon(Icons.filter_alt_off_outlined),
                    ),
                  ],
                ),
              ],
            ),
          ),
          Expanded(
            child: Consumer<ViolationBehaviorProvider>(
              builder: (context, provider, _) {
                return switch (provider.status) {
                  ViolationBehaviorStatus.idle ||
                  ViolationBehaviorStatus.loading => const Center(
                    child: CircularProgressIndicator(),
                  ),
                  ViolationBehaviorStatus.error => _ErrorState(
                    message: provider.errorMessage ?? 'Không thể tải dữ liệu.',
                    onRetry: _applyFilters,
                  ),
                  ViolationBehaviorStatus.ready =>
                    provider.items.isEmpty
                        ? const _EmptyState()
                        : RefreshIndicator(
                            onRefresh: () => provider.load(
                              search: _searchController.text,
                              severity: _severity,
                            ),
                            child: ListView.separated(
                              key: const Key('violation-behavior-list'),
                              padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
                              itemCount: provider.items.length,
                              separatorBuilder: (_, _) =>
                                  const SizedBox(height: 10),
                              itemBuilder: (_, index) => _BehaviorCard(
                                behavior: provider.items[index],
                              ),
                            ),
                          ),
                };
              },
            ),
          ),
        ],
      ),
    );
  }
}

class _BehaviorCard extends StatelessWidget {
  const _BehaviorCard({required this.behavior});

  final ViolationBehaviorModel behavior;

  @override
  Widget build(BuildContext context) {
    final color = switch (behavior.severity) {
      'low' => Colors.blueGrey,
      'medium' => Colors.blue,
      'high' => Colors.orange.shade800,
      'critical' => Colors.red.shade800,
      _ => Colors.grey,
    };
    final label = switch (behavior.severity) {
      'low' => 'Thấp',
      'medium' => 'Trung bình',
      'high' => 'Cao',
      'critical' => 'Nghiêm trọng',
      _ => behavior.severity,
    };

    return Card(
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
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Text(
                    behavior.behaviorName,
                    style: const TextStyle(
                      fontSize: 17,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                ),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 5,
                  ),
                  decoration: BoxDecoration(
                    color: color.withValues(alpha: 0.12),
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    label,
                    style: TextStyle(color: color, fontWeight: FontWeight.w700),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 6),
            Text(
              behavior.behaviorCode,
              style: const TextStyle(
                color: Color(0xFF64748B),
                fontFamily: 'monospace',
                fontWeight: FontWeight.w600,
              ),
            ),
            const SizedBox(height: 12),
            Text(behavior.description),
          ],
        ),
      ),
    );
  }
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
            key: const Key('retry-violation-behaviors'),
            onPressed: onRetry,
            icon: const Icon(Icons.refresh),
            label: const Text('Thử lại'),
          ),
        ],
      ),
    ),
  );
}

class _EmptyState extends StatelessWidget {
  const _EmptyState();

  @override
  Widget build(BuildContext context) => const Center(
    child: Padding(
      padding: EdgeInsets.all(24),
      child: Text(
        'Không có hành vi vi phạm phù hợp với bộ lọc.',
        textAlign: TextAlign.center,
      ),
    ),
  );
}
