import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/credibility_model.dart';
import '../../../providers/credibility_provider.dart';

class CredibilityTaskScreen extends StatefulWidget {
  const CredibilityTaskScreen({super.key, required this.history});

  final CredibilityHistoryModel history;

  @override
  State<CredibilityTaskScreen> createState() => _CredibilityTaskScreenState();
}

class _CredibilityTaskScreenState extends State<CredibilityTaskScreen> {
  final _formKey = GlobalKey<FormState>();
  final _contentController = TextEditingController();

  @override
  void initState() {
    super.initState();
    context.read<CredibilityProvider>().clearRestoreState();
  }

  @override
  void dispose() {
    _contentController.dispose();
    super.dispose();
  }

  String? _validateContent(String? value) {
    final content = value?.trim() ?? '';
    if (content.isEmpty) return 'Vui lòng nhập lý do yêu cầu khôi phục.';
    if (content.length < 10) return 'Lý do phải có ít nhất 10 ký tự.';
    if (content.length > 2000) return 'Lý do không được vượt quá 2000 ký tự.';
    return null;
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;

    final provider = context.read<CredibilityProvider>();
    final created = await provider.submitRestoreRequest(
      credibilityHistoryId: widget.history.historyId,
      requestContent: _contentController.text,
    );
    if (!mounted || !created) return;

    await showDialog<void>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        icon: const Icon(Icons.check_circle, color: Colors.green, size: 48),
        title: const Text('Đã gửi yêu cầu'),
        content: const Text(
          'Yêu cầu khôi phục điểm đã được ghi nhận và đang chờ nhân viên xét duyệt.',
        ),
        actions: [
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(),
            child: const Text('Đóng'),
          ),
        ],
      ),
    );
    if (mounted) Navigator.of(context).pop(true);
  }

  @override
  Widget build(BuildContext context) {
    final history = widget.history;

    return Scaffold(
      appBar: AppBar(title: const Text('Yêu cầu khôi phục điểm')),
      body: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(16),
          child: Form(
            key: _formKey,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'Lần trừ điểm cần xem xét',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        const SizedBox(height: 12),
                        _DetailRow(label: 'Lý do', value: history.reason),
                        _DetailRow(
                          label: 'Điểm đã trừ',
                          value: '${history.pointDelta}',
                          valueColor: Colors.red.shade700,
                        ),
                        _DetailRow(
                          label: 'Điểm sau thay đổi',
                          value: '${history.balanceAfter}',
                        ),
                        _DetailRow(
                          label: 'Thời gian',
                          value: _formatDate(history.createdAt),
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: 20),
                TextFormField(
                  key: const Key('restore-request-content'),
                  controller: _contentController,
                  minLines: 5,
                  maxLines: 8,
                  maxLength: 2000,
                  validator: _validateContent,
                  textCapitalization: TextCapitalization.sentences,
                  decoration: const InputDecoration(
                    labelText: 'Lý do yêu cầu khôi phục',
                    hintText:
                        'Mô tả vì sao lần trừ điểm này cần được xem xét lại...',
                    alignLabelWithHint: true,
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 8),
                Consumer<CredibilityProvider>(
                  builder: (context, provider, _) {
                    final error = provider.restoreErrorMessage;
                    return Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        if (error != null) ...[
                          Text(
                            error,
                            key: const Key('restore-request-error'),
                            style: TextStyle(color: Colors.red.shade700),
                          ),
                          const SizedBox(height: 12),
                        ],
                        FilledButton.icon(
                          key: const Key('submit-restore-request'),
                          onPressed: provider.isSubmittingRestore
                              ? null
                              : _submit,
                          icon: provider.isSubmittingRestore
                              ? const SizedBox.square(
                                  dimension: 18,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                  ),
                                )
                              : const Icon(Icons.send_outlined),
                          label: Text(
                            provider.isSubmittingRestore
                                ? 'Đang gửi...'
                                : 'Gửi yêu cầu',
                          ),
                        ),
                      ],
                    );
                  },
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  static String _formatDate(DateTime value) {
    final local = value.toLocal();
    final day = local.day.toString().padLeft(2, '0');
    final month = local.month.toString().padLeft(2, '0');
    final hour = local.hour.toString().padLeft(2, '0');
    final minute = local.minute.toString().padLeft(2, '0');
    return '$day/$month/${local.year} $hour:$minute';
  }
}

class _DetailRow extends StatelessWidget {
  const _DetailRow({required this.label, required this.value, this.valueColor});

  final String label;
  final String value;
  final Color? valueColor;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 130,
            child: Text(label, style: const TextStyle(color: Colors.black54)),
          ),
          Expanded(
            child: Text(
              value.isEmpty ? 'Không có thông tin' : value,
              style: TextStyle(color: valueColor, fontWeight: FontWeight.w600),
            ),
          ),
        ],
      ),
    );
  }
}
