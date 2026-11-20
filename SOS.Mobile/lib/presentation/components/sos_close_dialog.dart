import 'package:material_ui/material_ui.dart';

import '../../models/sos_close_reason.dart';
import '../../providers/sos_provider.dart';

Future<SosCloseReason?> showSosCloseReasonDialog(BuildContext context) {
  return showDialog<SosCloseReason>(
    context: context,
    barrierDismissible: false,
    builder: (_) => const _SosCloseReasonDialog(),
  );
}

class _SosCloseReasonDialog extends StatefulWidget {
  const _SosCloseReasonDialog();

  @override
  State<_SosCloseReasonDialog> createState() => _SosCloseReasonDialogState();
}

class _SosCloseReasonDialogState extends State<_SosCloseReasonDialog> {
  final _detailController = TextEditingController();
  var _selectedCode = 'safe';
  String? _error;

  @override
  void dispose() {
    _detailController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: const Text('Bạn có chắc muốn hủy SOS?'),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Người đang hỗ trợ sẽ nhận được thông báo khi SOS kết thúc.',
            ),
            const SizedBox(height: 12),
            RadioGroup<String>(
              groupValue: _selectedCode,
              onChanged: (value) => setState(() {
                _selectedCode = value!;
                _error = null;
              }),
              child: const Column(
                children: [
                  RadioListTile<String>(
                    contentPadding: EdgeInsets.zero,
                    value: 'safe',
                    title: Text('Tôi đã an toàn, không cần hỗ trợ nữa'),
                  ),
                  RadioListTile<String>(
                    contentPadding: EdgeInsets.zero,
                    value: 'accidental',
                    title: Text('Tôi vô tình kích hoạt SOS'),
                  ),
                  RadioListTile<String>(
                    contentPadding: EdgeInsets.zero,
                    value: 'other',
                    title: Text('Lý do khác'),
                  ),
                ],
              ),
            ),
            if (_selectedCode == 'other') ...[
              const SizedBox(height: 4),
              TextField(
                key: const ValueKey('sos-close-reason-detail'),
                controller: _detailController,
                autofocus: true,
                maxLength: 500,
                minLines: 2,
                maxLines: 4,
                decoration: InputDecoration(
                  labelText: 'Vui lòng nhập lý do',
                  errorText: _error,
                ),
                onChanged: (_) {
                  if (_error != null) setState(() => _error = null);
                },
              ),
            ],
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Không hủy'),
        ),
        FilledButton(
          key: const ValueKey('confirm-close-sos'),
          onPressed: () {
            final detail = _detailController.text.trim();
            if (_selectedCode == 'other' && detail.isEmpty) {
              setState(() => _error = 'Vui lòng nhập lý do.');
              return;
            }
            Navigator.pop(
              context,
              SosCloseReason(
                code: _selectedCode,
                detail: _selectedCode == 'other' ? detail : null,
              ),
            );
          },
          child: const Text('Xác nhận hủy'),
        ),
      ],
    );
  }
}

Future<void> confirmAndStopActiveSos(
  BuildContext context,
  SosProvider provider,
) async {
  if (!provider.isSosActive || provider.isStoppingSos) return;
  final reason = await showSosCloseReasonDialog(context);
  if (reason == null || !context.mounted) return;
  await provider.stopActiveSos(
    reasonCode: reason.code,
    reasonDetail: reason.detail,
  );
}
