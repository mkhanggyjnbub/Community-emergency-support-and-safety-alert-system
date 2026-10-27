import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../models/credibility_model.dart';
import '../../../providers/credibility_provider.dart';
import '../violation_behavior/violation_behavior_screen.dart';
import 'credibility_history_screen.dart';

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
    Provider.of<CredibilityProvider>(
      context,
      listen: false,
    ).fetchCurrentCredibility(targetUserId: widget.targetUserId);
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
        return const Color(0xFF0FAD7E);
    }
  }

  String _getPriorityText(int score) {
    if (score >= 80) return 'Ưu tiên cao';
    if (score >= 50) return 'Tiêu chuẩn';
    return 'Cần xác minh';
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
      return '✨ Điểm uy tín tuyệt vời! Tài khoản của bạn luôn được hệ thống ưu tiên kết nối tình nguyện viên cứu trợ nhanh nhất khi phát tín hiệu SOS.';
    }
    if (score >= 50) {
      return '💡 Duy trì điểm uy tín từ 80 trở lên để các yêu cầu cứu trợ khẩn cấp của bạn được tự động ưu tiên xử lý nhanh nhất.';
    }
    return '⚠️ Điểm uy tín của bạn đang ở mức thấp. Vui lòng gửi yêu cầu khôi phục điểm nếu bạn có vi phạm bị trừ điểm oan.';
  }

  String _formatResponseTime(double? seconds) {
    if (seconds == null || seconds <= 0) return '0s';
    final min = seconds ~/ 60;
    final sec = (seconds % 60).round();
    if (min == 0) return '${sec}s';
    return '${min}m ${sec}s';
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: const Color(0xFFF6F9F8),
      appBar: AppBar(
        title: const Text('Uy tín cộng đồng'),
        centerTitle: true,
        backgroundColor: const Color(0xFFF6F9F8),
        surfaceTintColor: Colors.transparent,
      ),
      body: Consumer<CredibilityProvider>(
        builder: (context, provider, child) {
          if (provider.isLoading) {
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
                      size: 64,
                      color: Colors.red,
                    ),
                    const SizedBox(height: 16),
                    Text(
                      provider.errorMessage!,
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
                      label: const Text('Thử lại'),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: const Color(0xFF0FAD7E),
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
            return const Center(child: Text('Không có dữ liệu điểm tin cậy.'));
          }

          final isSupporter = data.userType.toLowerCase() == 'supporter' ||
              (data.supportPoints != null && data.supportPoints! > 0);

          return RefreshIndicator(
            onRefresh: () async {
              await provider.fetchCurrentCredibility(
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
                const SizedBox(height: 20),
                const Text(
                  'CHỨC NĂNG UY TÍN',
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
                  iconColor: const Color(0xFF0FAD7E),
                  title: 'Lịch sử biến động điểm',
                  subtitle:
                      'Xem lịch sử thay đổi và gửi yêu cầu khôi phục điểm',
                  onTap: () {
                    Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (context) => CredibilityHistoryScreen(
                          targetUserId: widget.targetUserId,
                        ),
                      ),
                    );
                  },
                ),
                const SizedBox(height: 10),
                _buildActionCard(
                  icon: Icons.gavel_outlined,
                  iconBg: const Color(0xFFFFF3D6),
                  iconColor: const Color(0xFFF59E0B),
                  title: 'Quy định & Hành vi vi phạm',
                  subtitle:
                      'Tra cứu danh mục vi phạm và mức điểm phạt tương ứng',
                  onTap: () {
                    Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (context) =>
                            const ViolationBehaviorScreen(),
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
                        label: 'Điểm tin cậy',
                        value: '${data.credibilityScore}',
                        valueColor: scoreColor,
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: _buildStatBox(
                        label: 'Cấp độ',
                        value: data.credibilityStatus,
                        valueColor: statusColor,
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: _buildStatBox(
                        label: 'Ưu tiên SOS',
                        value: priorityText,
                        valueColor: priorityColor,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 20),
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text(
                      'Thang điểm uy tín (0 - 100)',
                      style: TextStyle(
                        fontSize: 13,
                        fontWeight: FontWeight.w600,
                        color: Color(0xFF64748B),
                      ),
                    ),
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
                GridView.count(
                  crossAxisCount: 2,
                  shrinkWrap: true,
                  physics: const NeverScrollableScrollPhysics(),
                  crossAxisSpacing: 10,
                  mainAxisSpacing: 10,
                  childAspectRatio: 1.6,
                  children: [
                    _buildSupporterStatCard(
                      label: 'Điểm cống hiến',
                      value: '${data.supportPoints ?? 0}',
                      icon: Icons.volunteer_activism_outlined,
                      accentColor: const Color(0xFF0284C7),
                    ),
                    _buildSupporterStatCard(
                      label: 'Nhiệm vụ đã nhận',
                      value: '${data.tasksDone ?? 0}',
                      icon: Icons.assignment_turned_in_outlined,
                      accentColor: const Color(0xFF0FAD7E),
                    ),
                    _buildSupporterStatCard(
                      label: 'Đã giải quyết',
                      value: '${data.tasksResolved ?? 0}',
                      icon: Icons.task_alt_outlined,
                      accentColor: const Color(0xFF16A34A),
                    ),
                    _buildSupporterStatCard(
                      label: 'Phản hồi TB',
                      value: _formatResponseTime(data.avgResponseSeconds),
                      icon: Icons.timer_outlined,
                      accentColor: const Color(0xFFF59E0B),
                    ),
                  ],
                ),
                const SizedBox(height: 20),
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text(
                      'Overall Credibility Score',
                      style: TextStyle(
                        fontSize: 13,
                        fontWeight: FontWeight.w600,
                        color: Color(0xFF64748B),
                      ),
                    ),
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
            style: const TextStyle(
              fontSize: 11,
              color: Color(0xFF64748B),
              fontWeight: FontWeight.w500,
            ),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
          const SizedBox(height: 4),
          Text(
            value,
            style: TextStyle(
              fontSize: 14,
              fontWeight: FontWeight.bold,
              color: valueColor,
            ),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
        ],
      ),
    );
  }

  Widget _buildSupporterStatCard({
    required String label,
    required String value,
    required IconData icon,
    required Color accentColor,
  }) {
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: const Color(0xFFF8FAFC),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: const Color(0xFFE2E8F0)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Text(
                label,
                style: const TextStyle(
                  fontSize: 11.5,
                  fontWeight: FontWeight.w600,
                  color: Color(0xFF64748B),
                ),
              ),
              Icon(icon, size: 18, color: accentColor),
            ],
          ),
          Text(
            value,
            style: TextStyle(
              fontSize: 18,
              fontWeight: FontWeight.bold,
              color: accentColor,
            ),
          ),
        ],
      ),
    );
  }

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
          decoration: BoxDecoration(
            color: iconBg,
            shape: BoxShape.circle,
          ),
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

