import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/notification_model.dart';
import '../../../providers/credibility_provider.dart';
import '../../../providers/notification_provider.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../components/sos_user_profile_popup.dart';
import '../credibility/credibility_task_screen.dart';
import '../credibility/credibility_access_screen.dart';
import '../credibility/credibility_history_screen.dart';
import '../credibility/credibility_restore_requests_screen.dart';
import '../credibility/penalty_appeal_screen.dart';

class NotificationScreen extends StatefulWidget {
  const NotificationScreen({super.key});

  @override
  State<NotificationScreen> createState() => _NotificationScreenState();
}

class _NotificationScreenState extends State<NotificationScreen> {
  static const int _initialNotificationCount = 10;
  static const int _loadMoreNotificationCount = 5;

  final ScrollController _scrollController = ScrollController();
  int _visibleNotificationCount = _initialNotificationCount;
  bool _loadedMoreForCurrentGesture = false;
  bool _loadingMore = false;
  int _loadMoreRevision = 0;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<NotificationProvider>().load();
    });
  }

  @override
  void dispose() {
    _loadMoreRevision++;
    _scrollController.dispose();
    super.dispose();
  }

  bool _handleScroll(ScrollNotification notification) {
    if (notification is ScrollStartNotification) {
      _loadedMoreForCurrentGesture = false;
    }

    final scrollingTowardEnd =
        notification is ScrollUpdateNotification &&
            (notification.scrollDelta ?? 0) > 0 ||
        notification is OverscrollNotification && notification.overscroll > 0;
    if (!_loadedMoreForCurrentGesture &&
        scrollingTowardEnd &&
        notification.metrics.extentAfter <= 200) {
      _loadedMoreForCurrentGesture = true;
      unawaited(_loadMore());
    }
    return false;
  }

  Future<void> _loadMore() async {
    final total = context.read<NotificationProvider>().notifications.length;
    if (_loadingMore || _visibleNotificationCount >= total) return;
    final revision = ++_loadMoreRevision;
    setState(() => _loadingMore = true);

    // Keep the progress state visible long enough for the user to notice it.
    await Future<void>.delayed(const Duration(milliseconds: 350));
    if (!mounted || revision != _loadMoreRevision) return;

    final currentTotal = context
        .read<NotificationProvider>()
        .notifications
        .length;
    setState(() {
      _visibleNotificationCount =
          (_visibleNotificationCount + _loadMoreNotificationCount).clamp(
            0,
            currentTotal,
          );
      _loadingMore = false;
    });
  }

  Future<void> _refresh() async {
    _loadMoreRevision++;
    setState(() {
      _visibleNotificationCount = _initialNotificationCount;
      _loadingMore = false;
    });
    await context.read<NotificationProvider>().load();
  }

  Widget _loadMoreFooter(int total) {
    if (total == 0) return const SizedBox.shrink();

    final hasMore = _visibleNotificationCount < total;
    final Widget status;
    if (_loadingMore) {
      status = const Row(
        key: ValueKey('loading-more'),
        mainAxisSize: MainAxisSize.min,
        children: [
          SizedBox.square(
            dimension: 18,
            child: CircularProgressIndicator(strokeWidth: 2),
          ),
          SizedBox(width: 10),
          Text('Loading more notifications...'),
        ],
      );
    } else if (hasMore) {
      status = const Row(
        key: ValueKey('has-more'),
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(Icons.keyboard_arrow_down),
          SizedBox(width: 6),
          Text('Scroll down to load more'),
        ],
      );
    } else {
      status = const Row(
        key: ValueKey('all-loaded'),
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(Icons.check_circle_outline),
          SizedBox(width: 6),
          Text('All notifications loaded'),
        ],
      );
    }

    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 20, horizontal: 16),
      child: Center(
        child: AnimatedSwitcher(
          duration: const Duration(milliseconds: 250),
          child: status,
        ),
      ),
    );
  }

  String _receivedAt(DateTime value) {
    final local = value.toLocal();
    String twoDigits(int number) => number.toString().padLeft(2, '0');
    return '${twoDigits(local.day)}/${twoDigits(local.month)}/${local.year} '
        '${twoDigits(local.hour)}:${twoDigits(local.minute)}';
  }

  String? _targetActionLabel(NotificationDetail detail) {
    switch (detail.type) {
      case 'credibility_point_changed':
        return 'View credibility history';
      case 'credibility_access_changed':
        return 'View access status';
      case 'support_point_changed':
        return 'View Support Point history';
      case 'credibility_restore_reviewed':
      case 'support_restore_reviewed':
        return 'View restore request';
      case 'violation_penalty_applied':
        return 'View point history';
      case 'penalty_decision_issued':
      case 'penalty_appeal_received':
      case 'penalty_appeal_reviewed':
        return 'View penalty decision';
      default:
        return null;
    }
  }

  void _openNotificationTarget(BuildContext dialog, NotificationDetail detail) {
    final supportHistory = detail.type == 'support_point_changed';
    final supportRestore = detail.type == 'support_restore_reviewed';
    Navigator.pop(dialog);
    if (const {
      'penalty_decision_issued',
      'penalty_appeal_received',
      'penalty_appeal_reviewed',
    }.contains(detail.type)) {
      final repository = context.read<CredibilityProvider>().penaltyAppeals;
      if (repository != null) {
        Navigator.of(context).push(
          MaterialPageRoute<void>(
            builder: (_) => PenaltyAppealScreen(
              repository: repository,
              initialId: detail.targetId,
            ),
          ),
        );
        return;
      }
    }
    if (detail.type == 'credibility_access_changed') {
      Navigator.of(context).push(
        MaterialPageRoute<void>(
          builder: (_) => const CredibilityAccessScreen(),
        ),
      );
      return;
    }
    if (detail.type == 'credibility_restore_reviewed' || supportRestore) {
      Navigator.of(context).push(
        MaterialPageRoute<void>(
          builder: (_) => CredibilityRestoreRequestsScreen(
            includeSupportPoints: supportRestore,
            initialSupportPoints: supportRestore,
          ),
        ),
      );
      return;
    }
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => CredibilityHistoryScreen(
          includeSupportPoints: supportHistory,
          initialSupportPoints: supportHistory,
        ),
      ),
    );
  }

  Future<void> _open(NotificationModel notification) async {
    final provider = context.read<NotificationProvider>();
    final detailFuture = provider.open(notification.id);
    await showDialog<void>(
      context: context,
      builder: (dialog) {
        var reviewing = false;
        String? reviewError;
        return StatefulBuilder(
          builder: (dialog, setDialogState) =>
              FutureBuilder<NotificationDetail>(
                future: detailFuture,
                builder: (dialog, snapshot) {
                  final detail = snapshot.data;
                  if (detail == null) {
                    return AlertDialog(
                      title: Text(notification.title),
                      content: Column(
                        mainAxisSize: MainAxisSize.min,
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(notification.summary),
                          const SizedBox(height: 16),
                          if (snapshot.hasError)
                            const Text(
                              'Unable to load full notification details.',
                            )
                          else
                            const LinearProgressIndicator(),
                        ],
                      ),
                      actions: [
                        TextButton(
                          onPressed: () => Navigator.pop(dialog),
                          child: const Text('Close'),
                        ),
                      ],
                    );
                  }
                  return AlertDialog(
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
                              notificationId: notification.id,
                              compact: true,
                            ),
                          if (detail.type != 'sos_alert') ...[
                            Text(
                              '${detail.type} · ${detail.createdAt.toLocal()}',
                            ),
                            if (detail.isExpired) const Text('Expired'),
                            const SizedBox(height: 12),
                          ],
                          Text(detail.content),
                          if (detail.safetyCircleRequest
                              case final request?) ...[
                            const SizedBox(height: 16),
                            _joinRequestProfile(request),
                          ],
                          if (detail.safetyCircleRemoval
                              case final removal?) ...[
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
                      if (detail.restorationHistory case final history?)
                        FilledButton(
                          onPressed:
                              [
                                'pending',
                                'approved',
                              ].contains(history.restoreRequestStatus)
                              ? null
                              : () {
                                  Navigator.pop(dialog);
                                  Navigator.of(context).push(
                                    MaterialPageRoute<void>(
                                      builder: (_) => CredibilityTaskScreen(
                                        history: history,
                                      ),
                                    ),
                                  );
                                },
                          child: Text(
                            history.restoreRequestStatus == 'pending'
                                ? 'Request pending'
                                : history.restoreRequestStatus == 'approved'
                                ? 'Points restored'
                                : 'Request restoration',
                          ),
                        )
                      else if (_targetActionLabel(detail) case final label?)
                        FilledButton(
                          onPressed: reviewing
                              ? null
                              : () => _openNotificationTarget(dialog, detail),
                          child: Text(label),
                        ),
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
                            Navigator.pushNamed(
                              context,
                              AppRoutes.safetyCircle,
                            );
                          },
                          child: const Text('Go to Safety Circle'),
                        ),
                      TextButton(
                        onPressed: reviewing
                            ? null
                            : () => Navigator.pop(dialog),
                        child: const Text('Close'),
                      ),
                    ],
                  );
                },
              ),
        );
      },
    );
  }

  Future<void> _delete(NotificationModel notification) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Delete notification?'),
        content: const Text(
          'This notification will be permanently removed from your account.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(dialog, true),
            child: const Text('Delete'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    try {
      await context.read<NotificationProvider>().deleteNotification(
        notification.id,
      );
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Unable to delete this notification.')),
      );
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

  String _displayValue(String? value) =>
      value?.trim().isNotEmpty == true ? value!.trim() : 'Not provided';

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
    backgroundColor: AppPalette.ground,
    appBar: AppBar(
      flexibleSpace: const AppHeaderBackground(),
      backgroundColor: AppPalette.headerStart,
      foregroundColor: Colors.white,
      surfaceTintColor: Colors.transparent,
      scrolledUnderElevation: 0,
      title: const Text(
        'Notification Center',
        style: TextStyle(
          color: Colors.white,
          fontSize: 20,
          fontWeight: FontWeight.w800,
        ),
      ),
    ),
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
        final visibleNotifications = provider.notifications.take(
          _visibleNotificationCount,
        );
        return NotificationListener<ScrollNotification>(
          onNotification: _handleScroll,
          child: RefreshIndicator(
            onRefresh: _refresh,
            child: ListView(
              key: const Key('notification-list'),
              controller: _scrollController,
              physics: const AlwaysScrollableScrollPhysics(),
              children: [
                if (provider.notifications.isEmpty)
                  const Padding(
                    padding: EdgeInsets.all(24),
                    child: Text('No notifications yet.'),
                  ),
                for (final item in visibleNotifications)
                  ListTile(
                    key: Key('notification-${item.id}'),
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
                      'From: ${item.senderName} (${item.senderRole})\n'
                      '${_receivedAt(item.createdAt)}',
                    ),
                    isThreeLine: true,
                    onTap: provider.busy ? null : () => _open(item),
                    trailing: IconButton(
                      tooltip: 'Delete notification',
                      onPressed: provider.deletingIds.contains(item.id)
                          ? null
                          : () => _delete(item),
                      icon: provider.deletingIds.contains(item.id)
                          ? const SizedBox.square(
                              dimension: 20,
                              child: CircularProgressIndicator(strokeWidth: 2),
                            )
                          : const Icon(Icons.delete_outline),
                    ),
                  ),
                _loadMoreFooter(provider.notifications.length),
              ],
            ),
          ),
        );
      },
    ),
  );
}
