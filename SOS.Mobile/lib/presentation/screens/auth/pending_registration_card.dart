import '../../../app/routes.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../../providers/auth_provider.dart';
import 'verify_otp_screen.dart';

class PendingRegistrationCard extends StatefulWidget {
  const PendingRegistrationCard({super.key});
  @override
  State<PendingRegistrationCard> createState() =>
      _PendingRegistrationCardState();
}

class _PendingRegistrationCardState extends State<PendingRegistrationCard> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<AuthProvider>().restorePendingRegistration();
    });
  }

  @override
  Widget build(BuildContext context) {
    final auth = context.watch<AuthProvider>(),
        pending = context.watch<AuthProvider>().pendingRegistration;
    if (pending == null) {
      if (auth.registrationRecoveryWarning == null) {
        return const SizedBox.shrink();
      }
      return Column(
        children: [
          Text(auth.registrationRecoveryWarning!),
          TextButton(
            onPressed: auth.restorePendingRegistration,
            child: const Text('Retry verification recovery'),
          ),
        ],
      );
    }
    return Card(
      color: const Color(0xFFF1F6E7),
      margin: const EdgeInsets.symmetric(vertical: 12),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const Text(
              'Finish email verification',
              style: TextStyle(fontWeight: FontWeight.w700),
            ),
            Text(pending.email),
            if (pending.codeExpired)
              const Text(
                'Your previous code has expired. Request a new code to continue.',
              ),
            if (auth.registrationRecoveryWarning != null)
              Text(auth.registrationRecoveryWarning!),
            TextButton(
              onPressed: auth.isLoading
                  ? null
                  : () => Navigator.of(context).push(
                      MaterialPageRoute<void>(
                        builder: (_) => VerifyOtpScreen(email: pending.email),
                      ),
                    ),
              child: const Text('Continue email verification'),
            ),
            TextButton(
              onPressed: auth.isLoading
                  ? null
                  : () async {
                      final cancelled = await auth.cancelPendingRegistration();
                      if (!context.mounted || !cancelled) return;
                      Navigator.of(context).pushNamed(AppRoutes.register);
                    },
              child: const Text('Use another email'),
            ),
          ],
        ),
      ),
    );
  }
}
