import 'package:material_ui/material_ui.dart';

import '../../models/notification_model.dart';

bool shouldShowManagedNotificationPopup(NotificationModel notification) =>
    const {
      'emergency',
      'sos_alert',
      'support_assignment',
      'rescue_accepted',
      'rescue_cancelled',
      'additional_rescue_accepted',
      'sos_support_continued',
      'sos_cancelled',
      'sos_safe',
      'supporter_lifecycle_changed',
      'evidence_access_requested',
    }.contains(notification.type) &&
    !notification.isRead;

Future<void> showManagedNotificationPopup(
  BuildContext context,
  NotificationModel notification, {
  Future<void> Function()? onAcknowledge,
}) {
  final vietnamTime = notification.createdAt.toUtc().add(
    const Duration(hours: 7),
  );
  final minute = vietnamTime.minute.toString().padLeft(2, '0');
  var acknowledging = false;
  String? acknowledgeError;
  return showDialog<void>(
    context: context,
    barrierDismissible: true,
    builder: (dialog) => StatefulBuilder(
      builder: (dialog, setDialogState) => AlertDialog(
        icon: const Icon(
          Icons.warning_amber_rounded,
          color: Colors.red,
          size: 56,
        ),
        title: Text(notification.title),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'From: ${notification.senderName} (${notification.senderRole})',
              style: Theme.of(dialog).textTheme.labelLarge,
            ),
            const SizedBox(height: 8),
            Text(notification.summary),
            const SizedBox(height: 12),
            Text(
              'Alert time: '
              '${vietnamTime.day.toString().padLeft(2, '0')}/'
              '${vietnamTime.month.toString().padLeft(2, '0')}/${vietnamTime.year} '
              '${vietnamTime.hour.toString().padLeft(2, '0')}:$minute (UTC+7)',
              style: Theme.of(dialog).textTheme.bodySmall,
            ),
            if (acknowledgeError != null) ...[
              const SizedBox(height: 12),
              Text(
                acknowledgeError!,
                style: TextStyle(color: Theme.of(dialog).colorScheme.error),
              ),
            ],
          ],
        ),
        actions: [
          FilledButton(
            onPressed: acknowledging
                ? null
                : () async {
                    setDialogState(() {
                      acknowledging = true;
                      acknowledgeError = null;
                    });
                    try {
                      await onAcknowledge?.call();
                      if (dialog.mounted) Navigator.pop(dialog);
                    } catch (_) {
                      if (!dialog.mounted) return;
                      setDialogState(() {
                        acknowledging = false;
                        acknowledgeError =
                            'Could not acknowledge this notification. Please try again.';
                      });
                    }
                  },
            child: acknowledging
                ? const SizedBox.square(
                    dimension: 18,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : const Text('Acknowledge'),
          ),
        ],
      ),
    ),
  );
}
