import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../providers/supporter_registration_provider.dart';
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
      if (mounted) context.read<SupporterRegistrationProvider>().load();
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
            if (state.canApply) ...[
              const SizedBox(height: 12),
              TextField(
                controller: reason,
                enabled: !p.busy,
                maxLength: 1000,
                maxLines: 4,
                decoration: const InputDecoration(
                  labelText:
                      'Why would you like to become a Supporter? (optional)',
                  alignLabelWithHint: true,
                  border: OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: 12),
              FilledButton(
                onPressed: p.busy
                    ? null
                    : () async {
                        final submitted = await p.load(reason: reason.text);
                        if (submitted && context.mounted) {
                          reason.clear();
                          ScaffoldMessenger.of(context).showSnackBar(
                            const SnackBar(
                              content: Text(
                                'Supporter application submitted. Please wait for review.',
                              ),
                            ),
                          );
                        }
                      },
                child: const Text('Submit application'),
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
