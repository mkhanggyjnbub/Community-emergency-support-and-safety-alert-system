import 'package:material_ui/material_ui.dart';
import '../../models/app_failure.dart';
import 'profile_widgets.dart';

class LogoutActionTile extends StatefulWidget {
  const LogoutActionTile({
    super.key,
    required this.prepareLogout,
    required this.logout,
    this.enabled = true,
  });
  final Future<void> Function() prepareLogout;
  final Future<void> Function() logout;
  final bool enabled;
  @override
  State<LogoutActionTile> createState() => _LogoutActionTileState();
}

class _LogoutActionTileState extends State<LogoutActionTile> {
  bool _busy = false, _loggingOut = false;
  Future<void> _confirm() async {
    if (_busy || !widget.enabled) return;
    setState(() => _busy = true);
    // Capture provider callbacks before navigation can dispose this tile.
    final prepareLogout = widget.prepareLogout, logout = widget.logout;
    try {
      final confirmed = await showDialog<bool>(
        context: context,
        builder: (dialogContext) => AlertDialog(
          title: const Text('Log out'),
          content: const Text(
            'Are you sure you want to log out of your account?',
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(dialogContext, false),
              child: const Text('Cancel'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(dialogContext, true),
              child: const Text('Log out'),
            ),
          ],
        ),
      );
      if (!mounted || confirmed != true) return;
      setState(() => _loggingOut = true);
      try {
        await prepareLogout();
      } catch (_) {
        debugPrint(
          'Could not complete location cleanup before logout; continuing sign-out.',
        );
      }
      // A location cleanup failure must never skip the actual authentication logout.
      await logout();
    } catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              error is AppFailure
                  ? error.message
                  : 'Could not finish logging out. Please try again.',
            ),
          ),
        );
      }
    } finally {
      if (mounted) {
        setState(() {
          _busy = false;
          _loggingOut = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) => Semantics(
    liveRegion: true,
    child: IgnorePointer(
      ignoring: _busy || !widget.enabled,
      child: ProfileActionTile(
        key: const ValueKey('profile-logout-tile'),
        icon: _loggingOut ? Icons.hourglass_top_rounded : Icons.logout_rounded,
        title: _loggingOut ? 'Logging out...' : 'Log out',
        subtitle: _loggingOut
            ? 'Please wait while your session is cleared.'
            : 'Sign out of your account.',
        isDestructive: true,
        onTap: _confirm,
      ),
    ),
  );
}
