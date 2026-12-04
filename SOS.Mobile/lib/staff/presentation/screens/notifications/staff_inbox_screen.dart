import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../models/staff_api_error.dart';
import '../../../models/staff_notification.dart';
import '../../../providers/notification_provider.dart';
import '../../../providers/session_provider.dart';

class StaffInboxScreen extends StatefulWidget {
  const StaffInboxScreen({super.key});

  @override
  State<StaffInboxScreen> createState() => _StaffInboxScreenState();
}

class _StaffInboxScreenState extends State<StaffInboxScreen> {
  static final _previewWhitespace = RegExp(r'\s+');
  late final NotificationProvider _notifications;
  bool _detailOpen = false;

  @override
  void initState() {
    super.initState();
    _notifications = context.read<NotificationProvider>();
    _notifications.openNotification.addListener(_openFromSystem);
    _openFromSystem();
  }

  @override
  void dispose() {
    _notifications.openNotification.removeListener(_openFromSystem);
    super.dispose();
  }

  void _openFromSystem() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted || _detailOpen) return;
      final pending = _notifications.openNotification;
      if (pending.value case final id?) {
        pending.value = null;
        unawaited(_showDetail(id));
      }
    });
    WidgetsBinding.instance.ensureVisualUpdate();
  }

  Future<void> _showDetail(String id) async {
    if (_detailOpen) return;
    _detailOpen = true;
    try {
      final session = context.read<SessionProvider>();
      final revision = session.revision;
      final detail = _notifications.readNotification(id);
      await showModalBottomSheet<void>(
        context: context,
        isScrollControlled: true,
        useSafeArea: true,
        showDragHandle: true,
        builder: (context) => ListenableBuilder(
          listenable: session,
          child: FutureBuilder<StaffNotification>(
            future: detail,
            builder: (context, snapshot) => Padding(
              padding: const EdgeInsets.fromLTRB(24, 0, 24, 28),
              child: snapshot.hasError
                  ? Text(StaffApiError.messageFor(snapshot.error!))
                  : switch (snapshot.data) {
                      final item? => SingleChildScrollView(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Text(
                              item.title,
                              style: Theme.of(context).textTheme.headlineSmall,
                            ),
                            const SizedBox(height: 8),
                            Text(
                              '${item.sender} · ${_formatDate(context, item.receivedAt)}',
                            ),
                            const SizedBox(height: 20),
                            SelectableText(item.body),
                          ],
                        ),
                      ),
                      null => const Padding(
                        padding: EdgeInsets.all(24),
                        child: Center(child: CircularProgressIndicator()),
                      ),
                    },
            ),
          ),
          builder: (context, child) =>
              session.session != null && session.revision == revision
              ? child!
              : const Padding(
                  padding: EdgeInsets.all(24),
                  child: Text('Sign in to view this notification.'),
                ),
        ),
      );
    } finally {
      _detailOpen = false;
      if (mounted && _notifications.openNotification.value != null) {
        _openFromSystem();
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final notifications = context.watch<NotificationProvider>();
    final session = context.watch<SessionProvider>();
    final primary = Theme.of(context).colorScheme.primary;
    return Scaffold(
      appBar: AppBar(
        title: const Text('Notifications'),
        backgroundColor: const Color(0xFFF5F7ED),
        actions: [
          IconButton(
            tooltip: 'Refresh notifications',
            onPressed: notifications.loading ? null : notifications.onResume,
            icon: const Icon(Icons.refresh_rounded),
          ),
          IconButton(
            tooltip: 'Sign out',
            onPressed: session.signingOut ? null : session.signOut,
            icon: const Icon(Icons.logout_rounded),
          ),
        ],
      ),
      body: SafeArea(
        top: false,
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 680),
            child: RefreshIndicator(
              onRefresh: notifications.refreshInbox,
              child: CustomScrollView(
                physics: const AlwaysScrollableScrollPhysics(),
                slivers: [
                  if (notifications.error case final error?)
                    SliverToBoxAdapter(
                      child: Padding(
                        padding: const EdgeInsets.fromLTRB(16, 8, 16, 4),
                        child: Text(
                          error,
                          style: TextStyle(
                            color: Theme.of(context).colorScheme.error,
                          ),
                        ),
                      ),
                    ),
                  if (notifications.notifications.isEmpty)
                    SliverFillRemaining(
                      hasScrollBody: false,
                      child: Center(
                        child: notifications.loading
                            ? const CircularProgressIndicator()
                            : Column(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Icon(
                                    Icons.notifications_none_rounded,
                                    size: 46,
                                    color: primary,
                                  ),
                                  const SizedBox(height: 12),
                                  Text(
                                    notifications.error == null
                                        ? 'No notifications yet'
                                        : 'Could not load notifications',
                                  ),
                                ],
                              ),
                      ),
                    )
                  else
                    SliverPadding(
                      padding: const EdgeInsets.fromLTRB(16, 12, 16, 20),
                      sliver: SliverList.separated(
                        itemCount: notifications.notifications.length,
                        separatorBuilder: (_, _) => const SizedBox(height: 8),
                        itemBuilder: (context, index) {
                          final item = notifications.notifications[index];
                          final preview = item.body.trim().replaceAll(
                            _previewWhitespace,
                            ' ',
                          );
                          return Card(
                            color: item.isRead
                                ? Colors.white
                                : const Color(0xFFE9F5E9),
                            margin: EdgeInsets.zero,
                            elevation: 0,
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(14),
                              side: const BorderSide(color: Color(0xFFDCE9DF)),
                            ),
                            child: ListTile(
                              onTap: () => _showDetail(item.id),
                              contentPadding: const EdgeInsets.symmetric(
                                vertical: 8,
                                horizontal: 14,
                              ),
                              leading: CircleAvatar(
                                backgroundColor: const Color(0xFFDFF0DF),
                                foregroundColor: primary,
                                child: Icon(
                                  item.isRead
                                      ? Icons.notifications_none_rounded
                                      : Icons.notifications_active_outlined,
                                ),
                              ),
                              title: Text(
                                item.title,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(
                                  fontWeight: item.isRead
                                      ? FontWeight.w400
                                      : FontWeight.w600,
                                ),
                              ),
                              subtitle: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  if (preview.isNotEmpty)
                                    Text(
                                      preview,
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                    ),
                                  const SizedBox(height: 4),
                                  Text(
                                    '${item.sender} · ${_formatDate(context, item.receivedAt)}',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: Theme.of(
                                      context,
                                    ).textTheme.bodySmall,
                                  ),
                                ],
                              ),
                              trailing: const Icon(Icons.chevron_right_rounded),
                            ),
                          );
                        },
                      ),
                    ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

String _formatDate(BuildContext context, DateTime date) {
  final localizations = MaterialLocalizations.of(context);
  final time = TimeOfDay.fromDateTime(date);
  return '${localizations.formatShortDate(date)} ${localizations.formatTimeOfDay(time)}';
}
