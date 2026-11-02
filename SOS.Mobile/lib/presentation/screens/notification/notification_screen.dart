import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../models/notification_model.dart';
import '../../../providers/notification_provider.dart';
import '../../../providers/safety_circle_provider.dart';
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
        builder: (dialog) {
          var reviewing = false;
          String? reviewError;
          return StatefulBuilder(
            builder: (dialog, setDialogState) => AlertDialog(
              title: Text(detail.title),
              content: SingleChildScrollView(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'From: ${detail.senderName} (${detail.senderRole})',
                      style: Theme.of(dialog).textTheme.labelLarge,
                    ),
                    const SizedBox(height: 8),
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
                    if (detail.safetyCircleRequest case final request?) ...[
                      const SizedBox(height: 16),
                      _joinRequestProfile(request),
                    ],
                    if (detail.safetyCircleRemoval case final removal?) ...[
                      const SizedBox(height: 16),
                      _removalProfile(removal),
                    ],
                    if (reviewError != null) ...[
                      const SizedBox(height: 12),
                      Text(
                        reviewError!,
                        style: TextStyle(
                          color: Theme.of(dialog).colorScheme.error,
                        ),
                      ),
                    ],
                    if (reviewing) ...[
                      const SizedBox(height: 12),
                      const Center(child: CircularProgressIndicator()),
                    ],
                  ],
                ),
              ),
              actions: [
                if (detail.safetyCircleRequest?.canReview == true) ...[
                  TextButton(
                    onPressed: reviewing
                        ? null
                        : () => _reviewJoinRequest(
                            dialog,
                            detail.safetyCircleRequest!,
                            false,
                            setDialogState,
                            (value) => reviewing = value,
                            (value) => reviewError = value,
                          ),
                    child: const Text('Decline'),
                  ),
                  FilledButton(
                    onPressed: reviewing
                        ? null
                        : () => _reviewJoinRequest(
                            dialog,
                            detail.safetyCircleRequest!,
                            true,
                            setDialogState,
                            (value) => reviewing = value,
                            (value) => reviewError = value,
                          ),
                    child: const Text('Approve'),
                  ),
                ],
                if (detail.type == 'safety_circle_request_result' ||
                    detail.type == 'safety_circle_member_joined')
                  FilledButton(
                    onPressed: () {
                      Navigator.pop(dialog);
                      Navigator.pushNamed(context, AppRoutes.safetyCircle);
                    },
                    child: const Text('Go to Safety Circle'),
                  ),
                TextButton(
                  onPressed: reviewing ? null : () => Navigator.pop(dialog),
                  child: const Text('Close'),
                ),
              ],
            ),
          );
        },
      );
    } catch (failure) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('Could not open notification: $failure')),
        );
      }
    }
  }

  Widget _joinRequestProfile(SafetyCircleJoinRequestDetail request) {
    final avatar = request.avatarUrl?.trim();
    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(
                  radius: 28,
                  backgroundImage: avatar?.isNotEmpty == true
                      ? NetworkImage(avatar!)
                      : null,
                  child: avatar?.isNotEmpty == true
                      ? null
                      : const Icon(Icons.person),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    request.fullName,
                    style: Theme.of(context).textTheme.titleMedium,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 12),
            Text('Gender: ${_displayValue(request.gender)}'),
            Text('Age: ${request.age?.toString() ?? 'Not provided'}'),
            Text('Phone: ${_displayValue(request.phoneNumber)}'),
            Text('Status: ${request.status}'),
          ],
        ),
      ),
    );
  }

  Widget _removalProfile(SafetyCircleRemovalDetail removal) {
    final avatar = removal.avatarUrl?.trim();
    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text('Removed by', style: Theme.of(context).textTheme.labelLarge),
            const SizedBox(height: 8),
            Row(
              children: [
                CircleAvatar(
                  radius: 28,
                  backgroundImage: avatar?.isNotEmpty == true
                      ? NetworkImage(avatar!)
                      : null,
                  child: avatar?.isNotEmpty == true
                      ? null
                      : const Icon(Icons.person),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    removal.fullName,
                    style: Theme.of(context).textTheme.titleMedium,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 12),
            Text('Gender: ${_displayValue(removal.gender)}'),
            Text('Age: ${removal.age?.toString() ?? 'Not provided'}'),
            Text('Phone: ${_displayValue(removal.phoneNumber)}'),
            Text('Removed at: ${removal.removedAt.toLocal()}'),
          ],
        ),
      ),
    );
  }

  String _displayValue(String? value) => value?.trim().isNotEmpty == true
      ? value!.trim()
      : 'Not provided';

  Future<void> _reviewJoinRequest(
    BuildContext dialog,
    SafetyCircleJoinRequestDetail request,
    bool approve,
    StateSetter setDialogState,
    ValueChanged<bool> setReviewing,
    ValueChanged<String?> setReviewError,
  ) async {
    setDialogState(() {
      setReviewing(true);
      setReviewError(null);
    });
    try {
      await context.read<SafetyCircleProvider>().reviewRequest(
        request.circleMemberId,
        approve,
      );
      if (!mounted || !dialog.mounted) return;
      Navigator.pop(dialog);
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            approve
                ? '${request.fullName} was approved.'
                : '${request.fullName} was declined.',
          ),
        ),
      );
    } catch (_) {
      if (!mounted || !dialog.mounted) return;
      setDialogState(() {
        setReviewing(false);
        setReviewError('Unable to review this request. Please try again.');
      });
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
                        ? '${item.summary}\nFrom: ${item.senderName} (${item.senderRole})'
                        : '${item.summary}\nFrom: ${item.senderName} (${item.senderRole})\n${item.createdAt.toLocal()}',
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
