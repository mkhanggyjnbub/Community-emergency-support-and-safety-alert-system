import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../providers/auth_provider.dart';

class DeviceLoginVerificationCard extends StatefulWidget {
  const DeviceLoginVerificationCard({super.key});

  @override
  State<DeviceLoginVerificationCard> createState() =>
      _DeviceLoginVerificationCardState();
}

class _DeviceLoginVerificationCardState
    extends State<DeviceLoginVerificationCard> {
  final _otp = TextEditingController();
  late final Timer _poll;

  @override
  void initState() {
    super.initState();
    _poll = Timer.periodic(const Duration(seconds: 5), (_) {
      if (WidgetsBinding.instance.lifecycleState == AppLifecycleState.resumed) {
        final auth = context.read<AuthProvider>();
        if (!auth.deviceLoginOtpSent) {
          unawaited(auth.completeDeviceVerification(automatic: true));
        }
      }
    });
  }

  @override
  void dispose() {
    _poll.cancel();
    _otp.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final auth = context.watch<AuthProvider>();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          'Confirm your sign-in',
          style: Theme.of(context).textTheme.headlineSmall,
        ),
        const SizedBox(height: 12),
        const Text(
          'Approve this request on your previous device, or verify with a code sent to your account email.',
        ),
        const SizedBox(height: 16),
        FilledButton(
          onPressed: auth.isSubmitting
              ? null
              : () => auth.completeDeviceVerification(),
          child: const Text('I approved on my other device'),
        ),
        OutlinedButton(
          onPressed: auth.isSubmitting ? null : auth.sendDeviceLoginOtp,
          child: Text(
            auth.deviceLoginOtpSent
                ? 'Send another code'
                : 'Send code by email',
          ),
        ),
        if (auth.deviceLoginOtpSent) ...[
          const SizedBox(height: 12),
          TextField(
            controller: _otp,
            keyboardType: TextInputType.number,
            autofillHints: const [AutofillHints.oneTimeCode],
            maxLength: 6,
            decoration: const InputDecoration(labelText: 'Email code'),
            onChanged: (_) => setState(() {}),
          ),
          FilledButton(
            onPressed:
                auth.isSubmitting || !RegExp(r'^\d{6}$').hasMatch(_otp.text)
                ? null
                : () => auth.completeDeviceVerification(otp: _otp.text),
            child: const Text('Verify code'),
          ),
        ],
        if (auth.errorMessage case final error?)
          Padding(
            padding: const EdgeInsets.only(top: 12),
            child: Text(
              error,
              style: TextStyle(color: Theme.of(context).colorScheme.error),
            ),
          ),
        TextButton(
          onPressed: auth.isSubmitting ? null : auth.cancelDeviceVerification,
          child: const Text('Back to sign-in'),
        ),
      ],
    );
  }
}
