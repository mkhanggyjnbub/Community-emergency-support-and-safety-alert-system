import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../app/routes.dart';
import '../../providers/notification_provider.dart';
import '../../services/notification_permission_service.dart';
import 'personal_qr.dart';

class NotificationBell extends StatelessWidget {
  const NotificationBell({super.key, this.permissionService});

  final NotificationPermissionService? permissionService;

  Future<void> _open(BuildContext context) async {
    final permissions = permissionService ?? NotificationPermissionService();
    try {
      if (await permissions.shouldGuide()) {
        if (!context.mounted) return;
        final proceed = await showDialog<bool>(
          context: context,
          builder: (dialog) => AlertDialog(
            title: const Text('Enable SOS notifications'),
            content: const Text(
              'Allow notifications, then check Floating notifications and '
              'Lock screen notifications in Emergency alerts settings.',
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(dialog, false),
                child: const Text('Not now'),
              ),
              FilledButton(
                onPressed: () => Navigator.pop(dialog, true),
                child: const Text('Continue to settings'),
              ),
            ],
          ),
        );
        if (proceed == true) {
          final opened = await permissions.requestAndOpenSettings();
          if (!opened && context.mounted) {
            ScaffoldMessenger.of(context).showSnackBar(
              const SnackBar(
                content: Text('Could not open notification settings.'),
              ),
            );
          }
        }
      }
    } catch (_) {
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Notification settings are unavailable right now.'),
          ),
        );
      }
    }
    if (context.mounted) Navigator.pushNamed(context, AppRoutes.notifications);
  }

  @override
  Widget build(BuildContext context) {
    final unread = context.select<NotificationProvider, int>(
      (provider) => provider.notifications.where((item) => !item.isRead).length,
    );
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        const PersonalQrButton(),
        IconButton(
          tooltip: unread == 0
              ? 'Notifications'
              : '$unread unread notifications',
          onPressed: () => _open(context),
          icon: Stack(
            clipBehavior: Clip.none,
            children: [
              const Icon(Icons.notifications_outlined),
              if (unread > 0)
                Positioned(
                  top: -7,
                  right: -9,
                  child: Container(
                    constraints: const BoxConstraints(
                      minWidth: 16,
                      minHeight: 16,
                    ),
                    padding: const EdgeInsets.symmetric(horizontal: 3),
                    decoration: const BoxDecoration(
                      color: Colors.red,
                      borderRadius: BorderRadius.all(Radius.circular(9)),
                    ),
                    child: Text(
                      unread > 99 ? '99+' : '$unread',
                      textAlign: TextAlign.center,
                      style: const TextStyle(color: Colors.white, fontSize: 10),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ],
    );
  }
}
