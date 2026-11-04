import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../models/app_failure.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/profile_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../services/location_service.dart';
import '../../components/notification_bell.dart';

class RescueScreen extends StatefulWidget {
  const RescueScreen({super.key});

  @override
  State<RescueScreen> createState() => _RescueScreenState();
}

class _RescueScreenState extends State<RescueScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _refresh());
  }

  Future<void> _refresh() async {
    if (!mounted || !context.read<ConnectivityProvider>().isOnline) return;
    await context.read<ProfileProvider>().fetchProfile(force: true);
  }

  Future<void> _setAvailability(bool value) async {
    final connectivity = context.read<ConnectivityProvider>();
    if (!connectivity.isOnline) {
      _showMessage('Connect to the internet to change this setting.');
      return;
    }

    try {
      await context.read<ProfileProvider>().updateSupportAvailability(value);
      if (!mounted) return;
      _showMessage(
        value
            ? 'You are now available to receive support requests.'
            : 'Receiving support requests has been paused.',
      );
    } on LocationPermissionSettingsRequired catch (error) {
      if (!mounted) return;
      await _showLocationSettingsDialog(error.message);
    } catch (error) {
      if (!mounted) return;
      _showMessage(
        error is AppFailure
            ? error.message
            : error is StateError
            ? error.message.toString()
            : 'Could not update your availability. Please try again.',
      );
    }
  }

  Future<void> _showLocationSettingsDialog(String message) async {
    final shouldOpen = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Allow background location'),
        content: Text(
          '$message\n\nAfter granting permission, return to the app and turn support availability on again.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Not now'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(dialogContext, true),
            child: const Text('Open settings'),
          ),
        ],
      ),
    );
    if (shouldOpen != true || !mounted) return;

    final opened = await context
        .read<ProfileProvider>()
        .openLocationPermissionSettings();
    if (!opened && mounted) {
      _showMessage(
        'Could not open app settings. Open it manually to allow location access.',
      );
    }
  }

  void _showMessage(String message) {
    if (!mounted) return;
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(SnackBar(content: Text(message)));
  }

  @override
  Widget build(BuildContext context) {
    final connectivity = context.watch<ConnectivityProvider>();
    final profile = context.watch<ProfileProvider>();
    final user = context.watch<SessionProvider>().currentUser;
    final isSupporter = user?.userType.toLowerCase() == 'supporter';
    final isAvailable = user?.isAvailableForSupport ?? false;
    final canChange = connectivity.isOnline && !profile.isSaving;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Rescue'),
        actions: const [NotificationBell()],
      ),
      body: RefreshIndicator(
        onRefresh: _refresh,
        child: ListView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.fromLTRB(20, 24, 20, 32),
          children: [
            Text(
              'Support availability',
              style: Theme.of(
                context,
              ).textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 8),
            Text(
              'Choose whether you are ready to receive community SOS requests.',
              style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                color: Theme.of(context).colorScheme.onSurfaceVariant,
                height: 1.45,
              ),
            ),
            const SizedBox(height: 24),
            if (!isSupporter)
              const _InformationPanel(
                icon: Icons.info_outline,
                title: 'Supporter account required',
                message:
                    'This setting is available only for approved Supporter accounts.',
              )
            else
              _AvailabilityPanel(
                isAvailable: isAvailable,
                isOnline: connectivity.isOnline,
                isSaving: profile.isSaving,
                onChanged: canChange ? _setAvailability : null,
              ),
            if (profile.isLoading && !profile.isSaving) ...[
              const SizedBox(height: 16),
              const LinearProgressIndicator(),
            ],
            if (profile.error != null && connectivity.isOnline) ...[
              const SizedBox(height: 16),
              _InformationPanel(
                icon: Icons.sync_problem_outlined,
                title: 'Could not refresh',
                message:
                    'Pull down to load the latest setting from the server.',
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _AvailabilityPanel extends StatelessWidget {
  const _AvailabilityPanel({
    required this.isAvailable,
    required this.isOnline,
    required this.isSaving,
    required this.onChanged,
  });

  final bool isAvailable;
  final bool isOnline;
  final bool isSaving;
  final ValueChanged<bool>? onChanged;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    return DecoratedBox(
      decoration: BoxDecoration(
        color: colors.surfaceContainerLow,
        borderRadius: BorderRadius.circular(20),
      ),
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    isAvailable ? 'Ready to help' : 'Not receiving requests',
                    style: Theme.of(context).textTheme.titleLarge?.copyWith(
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
                if (isSaving)
                  const SizedBox.square(
                    dimension: 28,
                    child: CircularProgressIndicator(strokeWidth: 2.5),
                  )
                else
                  Switch(value: isAvailable, onChanged: onChanged),
              ],
            ),
            const SizedBox(height: 10),
            Text(
              !isOnline
                  ? 'Offline · Connect to the internet to change this setting.'
                  : isSaving
                  ? 'Saving to the server…'
                  : isAvailable
                  ? 'New community SOS requests can be shown and sent to you.'
                  : 'Community SOS requests are paused until you turn this on.',
              style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                color: colors.onSurfaceVariant,
                height: 1.45,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _InformationPanel extends StatelessWidget {
  const _InformationPanel({
    required this.icon,
    required this.title,
    required this.message,
  });

  final IconData icon;
  final String title;
  final String message;

  @override
  Widget build(BuildContext context) => ListTile(
    contentPadding: const EdgeInsets.symmetric(horizontal: 4, vertical: 8),
    leading: Icon(icon),
    title: Text(title),
    subtitle: Text(message),
  );
}
