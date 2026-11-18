import 'package:material_ui/material_ui.dart';

import '../../models/sos_close_reason.dart';
import '../../providers/sos_provider.dart';

Future<SosCloseReason?> showSosCloseReasonDialog(BuildContext context) {
  var selectedCode = 'safe';
  final detailController = TextEditingController();
  String? error;

  return showDialog<SosCloseReason>(
    context: context,
    barrierDismissible: false,
    builder: (dialogContext) => StatefulBuilder(
      builder: (context, setDialogState) => AlertDialog(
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
                groupValue: selectedCode,
                onChanged: (value) => setDialogState(() {
                  selectedCode = value!;
                  error = null;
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
              if (selectedCode == 'other') ...[
                const SizedBox(height: 4),
                TextField(
                  key: const ValueKey('sos-close-reason-detail'),
                  controller: detailController,
                  autofocus: true,
                  maxLength: 500,
                  minLines: 2,
                  maxLines: 4,
                  decoration: InputDecoration(
                    labelText: 'Vui lòng nhập lý do',
                    errorText: error,
                  ),
                  onChanged: (_) {
                    if (error != null) setDialogState(() => error = null);
                  },
                ),
              ],
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext),
            child: const Text('Không hủy'),
          ),
          FilledButton(
            key: const ValueKey('confirm-close-sos'),
            onPressed: () {
              final detail = detailController.text.trim();
              if (selectedCode == 'other' && detail.isEmpty) {
                setDialogState(() => error = 'Vui lòng nhập lý do.');
                return;
              }
              Navigator.pop(
                dialogContext,
                SosCloseReason(
                  code: selectedCode,
                  detail: selectedCode == 'other' ? detail : null,
                ),
              );
            },
            child: const Text('Xác nhận hủy'),
          ),
        ],
      ),
    ),
  ).whenComplete(detailController.dispose);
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
