import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

Future<String?> showEvidenceAccessOtpDialog(
  BuildContext context, {
  required String reason,
  required String issuedOtp,
}) => showDialog<String>(
  context: context,
  barrierDismissible: false,
  builder: (_) =>
      _EvidenceAccessOtpDialog(reason: reason, issuedOtp: issuedOtp),
);

class _EvidenceAccessOtpDialog extends StatefulWidget {
  const _EvidenceAccessOtpDialog({
    required this.reason,
    required this.issuedOtp,
  });

  final String reason;
  final String issuedOtp;

  @override
  State<_EvidenceAccessOtpDialog> createState() =>
      _EvidenceAccessOtpDialogState();
}

class _EvidenceAccessOtpDialogState extends State<_EvidenceAccessOtpDialog> {
  final TextEditingController _controller = TextEditingController();
  String? _error;

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  void _confirm() {
    final otp = _controller.text.trim();
    if (!RegExp(r'^\d{6}$').hasMatch(otp)) {
      setState(() => _error = 'Enter the complete 6-digit code.');
      return;
    }
    Navigator.of(context).pop(otp);
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Enter approval OTP'),
    content: SingleChildScrollView(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text('Reason: ${widget.reason}'),
          const SizedBox(height: 12),
          const Text('Your in-app approval code is:'),
          const SizedBox(height: 6),
          SelectableText(widget.issuedOtp),
          const Text('This code expires in 5 minutes.'),
          const SizedBox(height: 12),
          TextField(
            controller: _controller,
            autofocus: true,
            keyboardType: TextInputType.number,
            inputFormatters: [FilteringTextInputFormatter.digitsOnly],
            maxLength: 6,
            decoration: InputDecoration(
              labelText: 'Approval OTP',
              errorText: _error,
            ),
            onSubmitted: (_) => _confirm(),
          ),
        ],
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.of(context).pop(),
        child: const Text('Cancel'),
      ),
      FilledButton(onPressed: _confirm, child: const Text('Confirm')),
    ],
  );
}
