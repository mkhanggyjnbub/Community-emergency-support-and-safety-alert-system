import 'package:flutter/material.dart';

import '../../models/notification_model.dart';

bool shouldShowManagedNotificationPopup(NotificationModel notification) =>
    notification.type == 'emergency';

Future<void> showManagedNotificationPopup(
  BuildContext context,
  NotificationModel notification,
) {
  final vietnamTime = notification.createdAt.toUtc().add(
    const Duration(hours: 7),
  );
  final minute = vietnamTime.minute.toString().padLeft(2, '0');
  return showDialog<void>(
    context: context,
    barrierDismissible: true,
    builder: (dialog) => AlertDialog(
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
        ],
      ),
      actions: [
        FilledButton(
          onPressed: () => Navigator.pop(dialog),
          child: const Text('Acknowledge'),
        ),
      ],
    ),
  );
}
