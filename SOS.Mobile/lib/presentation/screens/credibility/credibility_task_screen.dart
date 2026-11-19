import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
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
    if (content.isEmpty) {
      return 'Enter a reason.';
    }
    if (content.length < 10) {
      return 'The reason must contain at least 10 characters.';
    }
    if (content.length > 2000) {
      return 'The reason must not exceed 2000 characters.';
    }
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
        title: const Text('Request submitted'),
        content: const Text(
          'Your request is awaiting review.',
        ),
        actions: [
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(),
            child: const Text('Close'),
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
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Restore credibility'),
      ),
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
                          'Deduction to review',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        const SizedBox(height: 12),
                        _DetailRow(label: 'Reason', value: history.reason),
                        _DetailRow(
                          label: 'Points deducted',
                          value: '${history.pointDelta}',
                          valueColor: Colors.red.shade700,
                        ),
                        _DetailRow(
                          label: 'Balance after change',
                          value: '${history.balanceAfter}',
                        ),
                        _DetailRow(
                          label: 'Date and time',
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
                    labelText: 'Reason',
                    hintText:
                        'Explain why this deduction should be reviewed...',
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
                                ? 'Submitting...'
                                : 'Submit',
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
              value.isEmpty ? 'No information' : value,
              style: TextStyle(color: valueColor, fontWeight: FontWeight.w600),
            ),
          ),
        ],
      ),
    );
  }
}
