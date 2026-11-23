import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../providers/supporter_registration_provider.dart';
import '../../../providers/credibility_provider.dart';
import '../../components/credibility_access_guard.dart';
import '../credibility/credibility_access_screen.dart';
import '../../components/app_page_chrome.dart';

class SupporterRegistrationScreen extends StatefulWidget {
  const SupporterRegistrationScreen({super.key});
  @override
  State<SupporterRegistrationScreen> createState() =>
      _SupporterRegistrationScreenState();
}

class _SupporterRegistrationScreenState
    extends State<SupporterRegistrationScreen> {
  final reason = TextEditingController();
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) {
        context.read<SupporterRegistrationProvider>().load();
        context.read<CredibilityProvider>().fetchAccessStatus();
      }
    });
  }

  @override
  void dispose() {
    reason.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final p = context.watch<SupporterRegistrationProvider>(), state = p.state;
    final credibility = context.watch<CredibilityProvider>();
    final registrationAccess = credibility.accessFor('SUPPORTER_REGISTER');
    final registrationAllowed = registrationAccess?.isAllowed == true;
    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Register as Supporter'),
      ),
      body: ListView(
        padding: const EdgeInsets.all(20),
        children: [
          const AppPageIntro(
            icon: Icons.volunteer_activism_rounded,
            title: 'Help your community',
            subtitle:
                'Apply to respond to nearby SOS requests as a verified Supporter.',
          ),
          const SizedBox(height: 18),
          if (p.busy) const LinearProgressIndicator(),
          if (p.error != null)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 12),
              child: Text(
                p.error!,
                style: const TextStyle(color: AppPalette.emergency),
              ),
            ),
          if (state != null) ...[
            if (!state.verified) ...[
              const Text('Verify your identity through eKYC before applying.'),
              FilledButton.icon(
                onPressed: p.busy
                    ? null
                    : () async {
                        if (!await ensureCredibilityFeatureAccess(
                          context,
                          'SUPPORTER_REGISTER',
                          action:
                              'verify your identity for a Supporter application',
                        )) {
                          return;
                        }
                        if (!context.mounted) return;
                        await Navigator.pushNamed(context, AppRoutes.ekyc);
                        if (context.mounted) {
                          await context
                              .read<SupporterRegistrationProvider>()
                              .load();
                        }
                      },
                icon: const Icon(Icons.verified_user_outlined),
                label: const Text('Verify identity'),
              ),
            ],
            if (state.status != null)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Application detail: ${state.status == 'pending'
                            ? 'Pending review'
                            : state.status == 'approved'
                            ? 'Approved'
                            : 'Rejected'}',
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                      if (state.submittedAt != null)
                        Text('Submitted: ${state.submittedAt!.toLocal()}'),
                      if (state.reviewedAt != null)
                        Text('Reviewed: ${state.reviewedAt!.toLocal()}'),
                      if (state.reason != null) Text(state.reason!),
                      if (state.rejectionReason != null)
                        Text('Reason: ${state.rejectionReason}'),
                    ],
                  ),
                ),
              ),
            if (state.role == 'Supporter')
              const Text('Your account is already a Supporter.'),
            if (!state.canApply && state.eligibilityMessage != null)
              Card(
                color: const Color(0xFFFFF7ED),
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Text(state.eligibilityMessage!),
                ),
              ),
            if (state.canApply) ...[
              if (!registrationAllowed)
                Card(
                  color: const Color(0xFFFFF7ED),
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Icon(
                          Icons.lock_outline,
                          color: Color(0xFFB45309),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                registrationAccess == null
                                    ? credibility.accessErrorMessage ??
                                          'Unable to verify Supporter registration access. Check your connection and try again.'
                                    : registrationAccess.requiredScore >
                                          (credibility.accessStatus?.score ?? 0)
                                    ? 'Requires ${registrationAccess.requiredScore} credibility points. Current score: ${credibility.accessStatus?.score ?? 0}.'
                                    : registrationAccess.message,
                              ),
                              TextButton(
                                onPressed: () => Navigator.push(
                                  context,
                                  MaterialPageRoute<void>(
                                    builder: (_) =>
                                        const CredibilityAccessScreen(),
                                  ),
                                ),
                                child: const Text('View access status'),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              const SizedBox(height: 12),
              TextField(
                controller: reason,
                enabled: !p.busy && registrationAllowed,
                maxLength: 1000,
                maxLines: 4,
                decoration: InputDecoration(
                  labelText: state.applicationType == 'reinstatement'
                      ? 'Why should your Supporter access be restored? (optional)'
                      : 'Why would you like to become a Supporter? (optional)',
                  alignLabelWithHint: true,
                  border: OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: 12),
              FilledButton(
                onPressed: p.busy || !registrationAllowed
                    ? null
                    : () async {
                        final submitted = await p.load(reason: reason.text);
                        if (submitted && context.mounted) {
                          reason.clear();
                          ScaffoldMessenger.of(context).showSnackBar(
                            SnackBar(
                              content: Text(
                                state.applicationType == 'reinstatement'
                                    ? 'Supporter reinstatement request submitted. Please wait for review.'
                                    : 'Supporter application submitted. Please wait for review.',
                              ),
                            ),
                          );
                        }
                      },
                child: Text(
                  state.applicationType == 'reinstatement'
                      ? 'Request reinstatement'
                      : 'Submit application',
                ),
              ),
            ],
          ],
          TextButton(
            onPressed: p.busy ? null : () => p.load(),
            child: const Text('Refresh status'),
          ),
        ],
      ),
    );
  }
}
