import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../providers/notification_provider.dart';
import '../../components/sos_user_profile_popup.dart';

class NotificationScreen extends StatefulWidget {
  const NotificationScreen({super.key});

  @override
  State<NotificationScreen> createState() => _NotificationScreenState();
}

class _NotificationScreenState extends State<NotificationScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<NotificationProvider>().load();
    });
  }

  Future<void> _open(String id) async {
    final provider = context.read<NotificationProvider>();
    try {
      final detail = await provider.open(id);
      if (!mounted) return;
      await showDialog<void>(
        context: context,
        builder: (dialog) => AlertDialog(
          title: Text(detail.title),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                if (detail.type == 'sos_alert' &&
                    detail.targetType == 'sos_request' &&
                    detail.targetId != null &&
                    !detail.isExpired)
                  SosUserProfilePopup(
                    sosId: detail.targetId!,
                    notificationId: id,
                    compact: true,
                  ),
                if (detail.type != 'sos_alert') ...[
                  Text('${detail.type} · ${detail.createdAt.toLocal()}'),
                  if (detail.isExpired) const Text('Expired'),
                  const SizedBox(height: 12),
                ],
                Text(detail.content),
              ],
            ),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(dialog),
              child: const Text('Close'),
            ),
          ],
        ),
      );
    } catch (failure) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Could not open notification: $failure')),
        );
      }
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Notifications')),
    body: Consumer<NotificationProvider>(
      builder: (context, provider, _) {
        if (provider.loading && provider.notifications.isEmpty) {
          return const Center(child: CircularProgressIndicator());
        }
        if (provider.error != null && provider.notifications.isEmpty) {
          return Center(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(provider.error!),
                TextButton(
                  onPressed: provider.load,
                  child: const Text('Retry'),
                ),
              ],
            ),
          );
        }
        return RefreshIndicator(
          onRefresh: provider.load,
          child: ListView(
            children: [
              if (provider.notifications.isEmpty)
                const Padding(
                  padding: EdgeInsets.all(24),
                  child: Text('No notifications yet.'),
                ),
              for (final item in provider.notifications)
                ListTile(
                  leading: Icon(
                    item.isRead
                        ? Icons.notifications_none
                        : Icons.notifications_active,
                  ),
                  title: Text(
                    item.title,
                    style: TextStyle(
                      fontWeight: item.isRead
                          ? FontWeight.normal
                          : FontWeight.bold,
                    ),
                  ),
                  subtitle: Text(
                    item.type == 'sos_alert'
                        ? item.summary
                        : '${item.summary}\n${item.createdAt.toLocal()}',
                  ),
                  isThreeLine: true,
                  onTap: provider.busy ? null : () => _open(item.id),
                ),
            ],
          ),
        );
      },
    ),
  );
}
