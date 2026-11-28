import 'dart:async';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import '../../../providers/support_assignment_provider.dart';
import '../../../providers/rescue_provider.dart';
import '../../../app/routes.dart';
import '../../../providers/profile_provider.dart';
import '../../components/sos_user_profile_popup.dart';

class DispatcherRequestsPanel extends StatefulWidget {
  const DispatcherRequestsPanel({super.key});
  @override
  State<DispatcherRequestsPanel> createState() =>
      _DispatcherRequestsPanelState();
}

class _DispatcherRequestsPanelState extends State<DispatcherRequestsPanel>
    with WidgetsBindingObserver {
  Timer? _timer;
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) unawaited(context.read<SupportAssignmentProvider>().load());
    });
    _timer = Timer.periodic(const Duration(seconds: 15), (_) {
      if (mounted &&
          WidgetsBinding.instance.lifecycleState == AppLifecycleState.resumed) {
        unawaited(context.read<SupportAssignmentProvider>().load());
      }
    });
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed && mounted) {
      unawaited(context.read<SupportAssignmentProvider>().load());
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  Future<void> _respond(String id, bool accept) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text(
          accept ? 'Accept support request?' : 'Decline support request?',
        ),
        content: Text(
          accept
              ? 'Confirm that you are ready to help with this SOS.'
              : 'The Dispatcher will see that you declined this request.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(dialogContext, true),
            child: Text(accept ? 'Accept' : 'Decline'),
          ),
        ],
      ),
    );
    if (!mounted || confirmed != true) return;
    final success = await context.read<SupportAssignmentProvider>().respond(
      id,
      accept,
    );
    if (!mounted || !success) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          accept ? 'Support request accepted.' : 'Support request declined.',
        ),
      ),
    );
    if (accept) unawaited(context.read<RescueProvider>().load());
  }

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<SupportAssignmentProvider>();
    return Card(
      margin: const EdgeInsets.only(top: 24),
      child: Padding(
        padding: const EdgeInsets.all(18),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                const Icon(Icons.support_agent),
                const SizedBox(width: 10),
                const Expanded(
                  child: Text(
                    'Dispatcher requests',
                    style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700),
                  ),
                ),
                IconButton(
                  tooltip: 'Refresh requests',
                  onPressed: provider.online && !provider.loading
                      ? provider.load
                      : null,
                  icon: const Icon(Icons.refresh),
                ),
              ],
            ),
            const Text('Review SOS requests assigned to you by a Dispatcher.'),
            if (provider.loading) const LinearProgressIndicator(),
            if (!provider.online)
              const Text('Connect online to respond to requests.'),
            if (provider.error != null)
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: Text(
                  provider.error!,
                  style: TextStyle(color: Theme.of(context).colorScheme.error),
                ),
              ),
            if (provider.requests.isEmpty && !provider.loading)
              const Padding(
                padding: EdgeInsets.only(top: 12),
                child: Text('No pending Dispatcher requests.'),
              ),
            ...provider.requests.map(
              (a) => Padding(
                padding: const EdgeInsets.only(top: 16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    TextButton(
                      onPressed: () {
                        final profile = context.read<ProfileProvider>();
                        showDialog<void>(
                          context: context,
                          builder: (_) => ChangeNotifierProvider.value(
                            value: profile,
                            child: Dialog(
                              insetPadding: const EdgeInsets.all(24),
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(28),
                              ),
                              child: SosUserProfilePopup(sosId: a.sosId),
                            ),
                          ),
                        );
                      },
                      child: Text(
                        a.requesterName,
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                    Text(
                      a.requestType == 'RECOVERY_MISSION'
                          ? 'Probation recovery mission · Pending'
                          : a.requestType == 'REINFORCEMENT'
                          ? 'Reinforcement invitation · Pending'
                          : 'Dispatcher invitation · Pending',
                    ),
                    if (a.requestType == 'RECOVERY_MISSION')
                      const Text(
                        'Complete this Dispatcher-assigned mission to recover Support Points. Ready mode remains locked.',
                      ),
                    Text('Requested: ${a.assignedAt}'),
                    Wrap(
                      spacing: 10,
                      children: [
                        FilledButton(
                          onPressed:
                              provider.online &&
                                  !provider.loading &&
                                  !provider.responding.contains(a.id)
                              ? () => _respond(a.id, true)
                              : null,
                          child: const Text('Accept'),
                        ),
                        OutlinedButton(
                          onPressed:
                              provider.online &&
                                  !provider.loading &&
                                  !provider.responding.contains(a.id)
                              ? () => _respond(a.id, false)
                              : null,
                          child: const Text('Decline'),
                        ),
                        TextButton(
                          onPressed: () =>
                              Navigator.pushNamed(context, AppRoutes.map),
                          child: const Text('View map'),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
