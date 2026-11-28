import 'dart:async';

import 'dispatcher_requests_panel.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/app_failure.dart';
import '../../../models/credibility_model.dart';
import '../../../models/rescue_model.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/credibility_provider.dart';
import '../../../providers/profile_provider.dart';
import '../../../providers/rescue_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../services/location_service.dart';
import '../../components/notification_bell.dart';
import '../credibility/credibility_access_screen.dart';

enum _RescueView { requests, history }

class RescueScreen extends StatefulWidget {
  const RescueScreen({super.key});

  @override
  State<RescueScreen> createState() => _RescueScreenState();
}

class _RescueScreenState extends State<RescueScreen> {
  _RescueView _selectedView = _RescueView.requests;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _refresh());
  }

  Future<void> _refresh() async {
    if (!mounted || !context.read<ConnectivityProvider>().isOnline) return;
    await context.read<CredibilityProvider>().fetchAccessStatus();
    if (!mounted) return;
    await context.read<ProfileProvider>().fetchProfile(force: true);
    if (!mounted) return;
    final user = context.read<SessionProvider>().currentUser;
    if (user?.userType.toLowerCase() == 'supporter') {
      final rescue = context.read<RescueProvider>();
      if (_selectedView == _RescueView.history) {
        await rescue.loadHistory();
      } else if (user?.isAvailableForSupport == true) {
        await rescue.load();
      }
    }
  }

  void _selectView(_RescueView view) {
    if (_selectedView == view) return;
    setState(() => _selectedView = view);
    if (view == _RescueView.history) {
      final provider = context.read<RescueProvider>();
      if (provider.history.isEmpty && !provider.historyLoading) {
        unawaited(provider.loadHistory());
      }
    }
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
      if (value) await context.read<RescueProvider>().load();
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
    final rescue = context.watch<RescueProvider>();
    final credibility = context.watch<CredibilityProvider>();
    final user = context.watch<SessionProvider>().currentUser;
    final isSupporter = user?.userType.toLowerCase() == 'supporter';
    final isAvailable = user?.isAvailableForSupport ?? false;
    final availabilityAccess = credibility.accessFor('SUPPORTER_READY');
    final acceptAccess = credibility.accessFor('RESCUE_ACCEPT');
    final canTurnOnAvailability = availabilityAccess?.isAllowed == true;
    final canChange =
        connectivity.isOnline &&
        !profile.isSaving &&
        (isAvailable || canTurnOnAvailability);

    return Scaffold(
      backgroundColor: AppPalette.ground,
      appBar: AppBar(
        title: const Text('SOS requests'),
        actions: const [NotificationBell()],
        flexibleSpace: const AppHeaderBackground(),
      ),
      body: RefreshIndicator(
        onRefresh: _refresh,
        child: ListView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.fromLTRB(20, 24, 20, 32),
          children: [
            const _RescueIntro(),
            const SizedBox(height: 24),
            _AvailabilityPanel(
              isAvailable: isAvailable,
              isOnline: connectivity.isOnline,
              isSaving: profile.isSaving,
              isSupporter: isSupporter,
              onChanged: isSupporter && canChange ? _setAvailability : null,
            ),
            if (isSupporter &&
                !isAvailable &&
                availabilityAccess?.isAllowed != true) ...[
              const SizedBox(height: 12),
              _InformationPanel(
                icon: Icons.lock_outline,
                title: 'Ready status locked',
                message: availabilityAccess == null
                    ? credibility.accessErrorMessage ??
                          'Unable to verify Ready status access. Check your connection and try again.'
                    : _accessReason(availabilityAccess, credibility),
                onTap: () => Navigator.push(
                  context,
                  MaterialPageRoute<void>(
                    builder: (_) => const CredibilityAccessScreen(),
                  ),
                ),
              ),
            ],
            if (isSupporter) const DispatcherRequestsPanel(),
            if (isSupporter) ...[
              const SizedBox(height: 28),
              _RescueViewTabs(selected: _selectedView, onSelected: _selectView),
              const SizedBox(height: 20),
              if (_selectedView == _RescueView.history)
                _RescueHistorySection(
                  provider: rescue,
                  onRefresh: rescue.loadHistory,
                  onLoadMore: rescue.loadMoreHistory,
                  onViewDetails: _viewHistoryDetails,
                )
              else if (isAvailable)
                _RescueRequestSection(
                  provider: rescue,
                  onRefresh: rescue.load,
                  onAccept: _acceptRequest,
                  onViewRequestDetails: _viewRequestDetails,
                  canAccept: acceptAccess?.isAllowed == true,
                  restrictionMessage: acceptAccess == null
                      ? credibility.accessErrorMessage ??
                            'Unable to verify rescue acceptance access. Check your connection and try again.'
                      : acceptAccess.isAllowed == false
                      ? _accessReason(acceptAccess, credibility)
                      : null,
                )
              else
                const _InformationPanel(
                  icon: Icons.pause_circle_outline,
                  title: 'Requests are paused',
                  message:
                      'Turn on Ready to help to view and receive active SOS requests.',
                ),
            ],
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

  static String _accessReason(
    CredibilityFeatureAccessModel decision,
    CredibilityProvider provider,
  ) {
    final score = provider.accessStatus?.score ?? 0;
    if (decision.requiredScore > score) {
      return 'Requires ${decision.requiredScore} credibility points. Current score: $score.';
    }
    return decision.message;
  }

  Future<void> _acceptRequest(RescueModel request) async {
    try {
      final provider = context.read<RescueProvider>();
      await provider.accept(request.sosRequestId);
      if (!mounted) return;
      unawaited(provider.loadHistory());
      final detailsAvailable = provider.requests.any(
        (item) =>
            item.sosRequestId == request.sosRequestId && item.detail != null,
      );
      if (detailsAvailable) {
        final accepted = provider.requests.firstWhere(
          (item) => item.sosRequestId == request.sosRequestId,
        );
        await Navigator.pushNamed(
          context,
          AppRoutes.rescueRequestDetails,
          arguments: accepted.detail,
        );
      } else {
        _showMessage(
          'Support accepted. Refresh to load the protected details.',
        );
      }
    } catch (_) {
      if (!mounted) return;
      _showMessage(
        context.read<RescueProvider>().error ??
            'Could not accept this SOS request.',
      );
    }
  }

  Future<void> _viewRequestDetails(RescueModel request) async {
    var detail = request.detail;
    if (detail == null) {
      await context.read<RescueProvider>().load();
      if (!mounted) return;
      for (final item in context.read<RescueProvider>().requests) {
        if (item.sosRequestId == request.sosRequestId) {
          detail = item.detail;
          break;
        }
      }
    }
    if (!mounted) return;
    if (detail == null) {
      _showMessage('Could not load the protected rescue details.');
      return;
    }
    final changed = await Navigator.pushNamed<bool>(
      context,
      AppRoutes.rescueRequestDetails,
      arguments: detail,
    );
    if (changed == true && mounted) {
      await context.read<RescueProvider>().load();
      if (mounted) unawaited(context.read<RescueProvider>().loadHistory());
    }
  }

  Future<void> _viewHistoryDetails(RescueHistoryItem item) async {
    var detail = RescueDetail.fromHistory(item);
    try {
      detail = await context.read<RescueProvider>().getDetail(
        item.rescueRequestId,
      );
    } catch (_) {
      // The history snapshot remains usable if the protected detail refresh fails.
    }
    if (!mounted) return;
    await Navigator.pushNamed(
      context,
      AppRoutes.rescueRequestDetails,
      arguments: detail,
    );
  }
}

class _RescueIntro extends StatelessWidget {
  const _RescueIntro();

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(18),
    decoration: BoxDecoration(
      color: AppPalette.primarySoft,
      borderRadius: BorderRadius.circular(20),
      border: Border.all(color: AppPalette.border),
    ),
    child: Row(
      children: [
        Container(
          width: 50,
          height: 50,
          decoration: BoxDecoration(
            color: AppPalette.primary,
            borderRadius: BorderRadius.circular(16),
          ),
          child: const Icon(
            Icons.volunteer_activism_rounded,
            color: AppPalette.primaryInk,
            size: 28,
          ),
        ),
        const SizedBox(width: 14),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                'Community SOS requests',
                style: Theme.of(context).textTheme.titleLarge,
              ),
              const SizedBox(height: 4),
              const Text(
                'Review nearby emergencies, accept a mission, and coordinate support.',
                style: TextStyle(color: AppPalette.textMuted, height: 1.4),
              ),
            ],
          ),
        ),
      ],
    ),
  );
}

class _RescueViewTabs extends StatelessWidget {
  const _RescueViewTabs({required this.selected, required this.onSelected});

  final _RescueView selected;
  final ValueChanged<_RescueView> onSelected;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    return Semantics(
      label: 'Rescue views',
      child: Row(
        children: [
          for (final view in _RescueView.values)
            Expanded(
              child: InkWell(
                key: ValueKey('rescue-view-${view.name}'),
                onTap: () => onSelected(view),
                borderRadius: BorderRadius.circular(8),
                child: Container(
                  height: 44,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(
                    border: Border(
                      bottom: BorderSide(
                        width: 2,
                        color: selected == view
                            ? colors.primary
                            : colors.outlineVariant,
                      ),
                    ),
                  ),
                  child: Text(
                    view == _RescueView.requests ? 'Requests' : 'History',
                    style: Theme.of(context).textTheme.labelLarge?.copyWith(
                      color: selected == view
                          ? colors.onSurface
                          : colors.onSurfaceVariant,
                      fontWeight: selected == view
                          ? FontWeight.w700
                          : FontWeight.w500,
                    ),
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }
}

class _RescueHistorySection extends StatelessWidget {
  const _RescueHistorySection({
    required this.provider,
    required this.onRefresh,
    required this.onLoadMore,
    required this.onViewDetails,
  });

  final RescueProvider provider;
  final Future<void> Function() onRefresh;
  final Future<void> Function() onLoadMore;
  final Future<void> Function(RescueHistoryItem item) onViewDetails;

  @override
  Widget build(BuildContext context) {
    final items = provider.history;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    'Rescue history',
                    style: Theme.of(context).textTheme.titleLarge?.copyWith(
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  const SizedBox(height: 4),
                  Text(
                    provider.historyTotalCount == 0
                        ? 'Your accepted rescue requests appear here.'
                        : '${provider.historyTotalCount} rescue ${provider.historyTotalCount == 1 ? 'request' : 'requests'}',
                    style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                      color: Theme.of(context).colorScheme.onSurfaceVariant,
                    ),
                  ),
                ],
              ),
            ),
            IconButton(
              tooltip: 'Refresh rescue history',
              onPressed: provider.historyLoading ? null : onRefresh,
              icon: const Icon(Icons.refresh_rounded),
            ),
          ],
        ),
        const SizedBox(height: 14),
        if (provider.historyLoading && items.isEmpty)
          const _RescueLoadingPanel()
        else if (provider.historyError != null && items.isEmpty)
          _RescueErrorPanel(message: provider.historyError!, onRetry: onRefresh)
        else if (items.isEmpty)
          const _EmptyRescueHistoryPanel()
        else ...[
          if (provider.historyError != null) ...[
            _RescueErrorPanel(
              message: provider.historyError!,
              onRetry: provider.hasMoreHistory ? onLoadMore : onRefresh,
            ),
            const SizedBox(height: 10),
          ],
          for (var index = 0; index < items.length; index++) ...[
            _RescueHistoryRow(
              item: items[index],
              onViewDetails: () => onViewDetails(items[index]),
            ),
            if (index != items.length - 1) const SizedBox(height: 10),
          ],
          if (provider.hasMoreHistory) ...[
            const SizedBox(height: 14),
            OutlinedButton(
              key: const ValueKey('load-more-rescue-history'),
              onPressed: provider.historyLoadingMore ? null : onLoadMore,
              child: provider.historyLoadingMore
                  ? const SizedBox.square(
                      dimension: 18,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : const Text('Load more'),
            ),
          ],
        ],
      ],
    );
  }
}

class _RescueHistoryRow extends StatelessWidget {
  const _RescueHistoryRow({required this.item, required this.onViewDetails});

  final RescueHistoryItem item;
  final VoidCallback onViewDetails;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    final initial = item.requesterName.trim().isEmpty
        ? '?'
        : item.requesterName.trim().characters.first.toUpperCase();
    return DecoratedBox(
      key: ValueKey('rescue-history-${item.rescueRequestId}'),
      decoration: BoxDecoration(
        color: colors.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: colors.outlineVariant),
      ),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(
                  radius: 18,
                  backgroundColor: colors.surfaceContainerHighest,
                  foregroundColor: colors.onSurfaceVariant,
                  child: Text(initial),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    item.requesterName,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: Theme.of(context).textTheme.titleMedium?.copyWith(
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                _RescueStatusLabel(status: item.rescueStatus),
              ],
            ),
            if (item.message.trim().isNotEmpty) ...[
              const SizedBox(height: 12),
              Text(
                item.message.trim(),
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
                style: Theme.of(context).textTheme.bodyMedium,
              ),
            ],
            const SizedBox(height: 12),
            Wrap(
              spacing: 12,
              runSpacing: 6,
              children: [
                _HistoryMeta(
                  icon: Icons.schedule_outlined,
                  text: _historyDate(item.assignedAt),
                ),
                _HistoryMeta(
                  icon: Icons.warning_amber_rounded,
                  text: _dangerText(item.dangerLevel),
                ),
              ],
            ),
            if (item.cancelReason?.trim().isNotEmpty == true) ...[
              const SizedBox(height: 10),
              Text(
                'Cancelled: ${item.cancelReason!.trim()}',
                style: Theme.of(
                  context,
                ).textTheme.bodySmall?.copyWith(color: colors.error),
              ),
            ],
            const SizedBox(height: 14),
            Align(
              alignment: Alignment.centerRight,
              child: OutlinedButton.icon(
                key: ValueKey('view-rescue-history-${item.rescueRequestId}'),
                onPressed: onViewDetails,
                icon: const Icon(Icons.open_in_new, size: 18),
                label: const Text('View details'),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _HistoryMeta extends StatelessWidget {
  const _HistoryMeta({required this.icon, required this.text});

  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      Icon(
        icon,
        size: 15,
        color: Theme.of(context).colorScheme.onSurfaceVariant,
      ),
      const SizedBox(width: 5),
      Text(
        text,
        style: Theme.of(context).textTheme.bodySmall?.copyWith(
          color: Theme.of(context).colorScheme.onSurfaceVariant,
        ),
      ),
    ],
  );
}

class _RescueStatusLabel extends StatelessWidget {
  const _RescueStatusLabel({required this.status});

  final String status;

  @override
  Widget build(BuildContext context) {
    final normalized = status.toLowerCase();
    final (background, foreground) = switch (normalized) {
      'completed' => (const Color(0xFFDCF4E4), const Color(0xFF205C35)),
      'cancelled' => (const Color(0xFFFFE8E6), const Color(0xFF8D2520)),
      'arrived' ||
      'en_route' => (const Color(0xFFE7F0FF), const Color(0xFF274F82)),
      _ => (const Color(0xFFF0F1ED), const Color(0xFF4C5148)),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(6),
      ),
      child: Text(
        _statusText(normalized),
        style: TextStyle(
          color: foreground,
          fontSize: 11,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
  }
}

class _EmptyRescueHistoryPanel extends StatelessWidget {
  const _EmptyRescueHistoryPanel();

  @override
  Widget build(BuildContext context) => Container(
    key: const ValueKey('empty-rescue-history'),
    padding: const EdgeInsets.all(18),
    decoration: BoxDecoration(
      color: Theme.of(context).colorScheme.surfaceContainerLow,
      borderRadius: BorderRadius.circular(16),
    ),
    child: const Text(
      'No rescue history yet. Requests you accept will be recorded here.',
      style: TextStyle(height: 1.45),
    ),
  );
}

class _RescueRequestSection extends StatelessWidget {
  const _RescueRequestSection({
    required this.provider,
    required this.onRefresh,
    required this.onAccept,
    required this.onViewRequestDetails,
    required this.canAccept,
    this.restrictionMessage,
  });

  final RescueProvider provider;
  final Future<void> Function() onRefresh;
  final Future<void> Function(RescueModel request) onAccept;
  final Future<void> Function(RescueModel request) onViewRequestDetails;
  final bool canAccept;
  final String? restrictionMessage;

  @override
  Widget build(BuildContext context) {
    final requests = provider.requests;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                'Nearby requests',
                style: Theme.of(
                  context,
                ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
              ),
            ),
            IconButton(
              tooltip: 'Refresh SOS requests',
              onPressed: provider.loading ? null : onRefresh,
              icon: const Icon(Icons.refresh_rounded),
            ),
          ],
        ),
        Text(
          requests.isEmpty
              ? 'Active SOS requests near your support area appear here.'
              : '${requests.length} active SOS ${requests.length == 1 ? 'request' : 'requests'}',
          style: Theme.of(context).textTheme.bodyMedium?.copyWith(
            color: Theme.of(context).colorScheme.onSurfaceVariant,
          ),
        ),
        const SizedBox(height: 14),
        if (!canAccept && restrictionMessage != null) ...[
          _InformationPanel(
            icon: Icons.lock_outline,
            title: 'New rescue missions locked',
            message: restrictionMessage!,
            onTap: () => Navigator.push(
              context,
              MaterialPageRoute<void>(
                builder: (_) => const CredibilityAccessScreen(),
              ),
            ),
          ),
          const SizedBox(height: 12),
        ],
        if (provider.loading && requests.isEmpty)
          const _RescueLoadingPanel()
        else if (provider.error != null && requests.isEmpty)
          _RescueErrorPanel(message: provider.error!, onRetry: onRefresh)
        else if (requests.isEmpty)
          const _EmptyRescuePanel()
        else ...[
          if (provider.error != null) ...[
            _RescueErrorPanel(message: provider.error!, onRetry: onRefresh),
            const SizedBox(height: 10),
          ],
          for (var index = 0; index < requests.length; index++) ...[
            _RescueRequestRow(
              request: requests[index],
              accepting: provider.isAccepting(requests[index].sosRequestId),
              onAccept: () => onAccept(requests[index]),
              canAccept: canAccept,
              onViewRequestDetails: () => onViewRequestDetails(requests[index]),
            ),
            if (index != requests.length - 1) const SizedBox(height: 10),
          ],
        ],
      ],
    );
  }
}

class _RescueRequestRow extends StatelessWidget {
  const _RescueRequestRow({
    required this.request,
    required this.accepting,
    required this.onAccept,
    required this.onViewRequestDetails,
    required this.canAccept,
  });

  final RescueModel request;
  final bool accepting;
  final VoidCallback onAccept;
  final VoidCallback onViewRequestDetails;
  final bool canAccept;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    final detail = request.detail;
    return Material(
      key: ValueKey('rescue-request-${request.sosRequestId}'),
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: const BorderSide(color: Color(0xFFE3E8DF)),
      ),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: request.isSupporting && detail != null
            ? onViewRequestDetails
            : null,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text(
                      detail?.requesterName ?? 'Nearby SOS request',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: Theme.of(context).textTheme.titleMedium?.copyWith(
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  _DangerLabel(level: request.dangerLevel),
                ],
              ),
              const SizedBox(height: 7),
              Text(
                '${_relativeTime(request.triggeredAt)} · ${request.distanceBand}',
                style: Theme.of(context).textTheme.bodySmall?.copyWith(
                  color: colors.onSurfaceVariant,
                  height: 1.35,
                ),
              ),
              if (request.isWaitingForSupport) ...[
                const SizedBox(height: 7),
                _SupportWaitIndicator(request: request),
              ],
              if (request.isSupporting) ...[
                const SizedBox(height: 6),
                if (detail == null)
                  const Text(
                    'Support accepted. Loading protected details…',
                    style: TextStyle(
                      color: Color(0xFF2E641F),
                      fontSize: 12,
                      fontWeight: FontWeight.w600,
                    ),
                  )
                else ...[
                  if (detail.message.trim().isNotEmpty)
                    Text(
                      detail.message,
                      style: Theme.of(context).textTheme.bodyMedium,
                    ),
                  const SizedBox(height: 5),
                  Text(
                    'Location updated ${_relativeTime(detail.locationCapturedAt)}',
                    style: Theme.of(context).textTheme.bodySmall?.copyWith(
                      color: colors.onSurfaceVariant,
                      height: 1.35,
                    ),
                  ),
                ],
              ],
              const SizedBox(height: 14),
              SizedBox(
                width: double.infinity,
                height: 44,
                child: request.isSupporting
                    ? FilledButton.tonalIcon(
                        key: ValueKey('open-rescue-${request.sosRequestId}'),
                        onPressed: onViewRequestDetails,
                        icon: const Icon(Icons.arrow_forward_rounded, size: 18),
                        label: const Text('View details'),
                      )
                    : FilledButton.icon(
                        key: ValueKey('accept-rescue-${request.sosRequestId}'),
                        onPressed: accepting || !canAccept ? null : onAccept,
                        style: FilledButton.styleFrom(
                          backgroundColor: const Color(0xFF263D1B),
                        ),
                        icon: accepting
                            ? const SizedBox.square(
                                dimension: 17,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2,
                                  color: Colors.white,
                                ),
                              )
                            : const Icon(Icons.volunteer_activism_outlined),
                        label: Text(
                          accepting ? 'Accepting…' : 'Accept SOS request',
                        ),
                      ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _SupportWaitIndicator extends StatefulWidget {
  const _SupportWaitIndicator({required this.request});

  final RescueModel request;

  @override
  State<_SupportWaitIndicator> createState() => _SupportWaitIndicatorState();
}

class _SupportWaitIndicatorState extends State<_SupportWaitIndicator> {
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    _timer = Timer.periodic(const Duration(seconds: 1), (_) {
      if (mounted) setState(() {});
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final remaining = widget.request.supportWaitRemainingSeconds();
    if (remaining > 0) {
      return Text(
        'Waiting for Supporter · 00:${remaining.toString().padLeft(2, '0')}',
        key: ValueKey('support-wait-countdown-${widget.request.sosRequestId}'),
        style: const TextStyle(
          color: Color(0xFF6B7438),
          fontSize: 12,
          fontWeight: FontWeight.w700,
        ),
      );
    }
    return Row(
      key: ValueKey('support-wait-warning-${widget.request.sosRequestId}'),
      children: const [
        Icon(Icons.warning_amber_rounded, size: 19, color: Color(0xFFB42318)),
        SizedBox(width: 6),
        Expanded(
          child: Text(
            'No Supporter after 60 seconds',
            style: TextStyle(
              color: Color(0xFFB42318),
              fontSize: 12,
              fontWeight: FontWeight.w700,
            ),
          ),
        ),
      ],
    );
  }
}

class _DangerLabel extends StatelessWidget {
  const _DangerLabel({required this.level});

  final String level;

  @override
  Widget build(BuildContext context) {
    final high = level.toLowerCase() == 'high';
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: high ? const Color(0xFFFFECEB) : const Color(0xFFFFF7E6),
        borderRadius: BorderRadius.circular(999),
      ),
      child: Text(
        _dangerText(level),
        style: TextStyle(
          color: high ? const Color(0xFF9D201B) : const Color(0xFF795B22),
          fontSize: 11,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
  }
}

class _EmptyRescuePanel extends StatelessWidget {
  const _EmptyRescuePanel();

  @override
  Widget build(BuildContext context) => Container(
    key: const ValueKey('empty-rescue-requests'),
    padding: const EdgeInsets.all(18),
    decoration: BoxDecoration(
      color: Theme.of(context).colorScheme.surfaceContainerLow,
      borderRadius: BorderRadius.circular(16),
    ),
    child: const Text(
      'No active SOS requests are available right now. Keep Ready to help on to receive new requests.',
      style: TextStyle(height: 1.45),
    ),
  );
}

class _RescueLoadingPanel extends StatelessWidget {
  const _RescueLoadingPanel();

  @override
  Widget build(BuildContext context) => Container(
    key: const ValueKey('loading-rescue-requests'),
    height: 76,
    alignment: Alignment.center,
    decoration: BoxDecoration(
      color: Theme.of(context).colorScheme.surfaceContainerLow,
      borderRadius: BorderRadius.circular(16),
    ),
    child: const CircularProgressIndicator(strokeWidth: 2.5),
  );
}

class _RescueErrorPanel extends StatelessWidget {
  const _RescueErrorPanel({required this.message, required this.onRetry});

  final String message;
  final Future<void> Function() onRetry;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.fromLTRB(14, 10, 6, 10),
    decoration: BoxDecoration(
      color: const Color(0xFFFFF7E6),
      borderRadius: BorderRadius.circular(12),
      border: Border.all(color: const Color(0xFFF2D39A)),
    ),
    child: Row(
      children: [
        Expanded(child: Text(message, style: const TextStyle(fontSize: 12))),
        TextButton(onPressed: onRetry, child: const Text('Retry')),
      ],
    ),
  );
}

String _dangerText(String level) => switch (level.toLowerCase()) {
  'high' => 'High danger',
  'medium' => 'Medium danger',
  'low' => 'Low danger',
  _ => 'SOS',
};

String _relativeTime(DateTime value) {
  final elapsed = DateTime.now().toUtc().difference(value.toUtc());
  if (elapsed.inMinutes < 1) return 'Just now';
  if (elapsed.inMinutes < 60) return '${elapsed.inMinutes} min ago';
  return '${elapsed.inHours} h ago';
}

String _historyDate(DateTime value) {
  final local = value.toLocal();
  final day = local.day.toString().padLeft(2, '0');
  final month = local.month.toString().padLeft(2, '0');
  final hour = local.hour.toString().padLeft(2, '0');
  final minute = local.minute.toString().padLeft(2, '0');
  return '$day/$month/${local.year} $hour:$minute';
}

String _statusText(String status) => switch (status) {
  'en_route' => 'En route',
  'arrived' => 'Arrived',
  'reserved' => 'Waiting for Customer confirmation',
  'completed' => 'Completed',
  'cancelled' => 'Cancelled',
  'accepted' => 'Accepted',
  _ => status.isEmpty ? 'Unknown' : status,
};

class _AvailabilityPanel extends StatelessWidget {
  const _AvailabilityPanel({
    required this.isAvailable,
    required this.isOnline,
    required this.isSaving,
    required this.isSupporter,
    required this.onChanged,
  });

  final bool isAvailable;
  final bool isOnline;
  final bool isSaving;
  final bool isSupporter;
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
                    'Ready to help',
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
                  Switch(
                    key: const ValueKey('ready-to-help-toggle'),
                    value: isAvailable,
                    onChanged: onChanged,
                  ),
              ],
            ),
            const SizedBox(height: 10),
            Text(
              !isSupporter
                  ? 'An approved Supporter account is required to receive SOS requests.'
                  : !isOnline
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
    this.onTap,
  });

  final IconData icon;
  final String title;
  final String message;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => ListTile(
    contentPadding: const EdgeInsets.symmetric(horizontal: 4, vertical: 8),
    leading: Icon(icon),
    title: Text(title),
    subtitle: Text(message),
    trailing: onTap == null ? null : const Icon(Icons.chevron_right_rounded),
    onTap: onTap,
  );
}
