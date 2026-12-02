import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/report_model.dart';
import '../../../models/sos_model.dart';
import '../../../providers/sos_provider.dart';
import '../../components/app_page_chrome.dart';
import '../../components/sos_close_dialog.dart';
import '../report/submit_report_screen.dart';

class SosTrackingScreen extends StatefulWidget {
  const SosTrackingScreen({super.key});

  @override
  State<SosTrackingScreen> createState() => _SosTrackingScreenState();
}

class _SosTrackingScreenState extends State<SosTrackingScreen>
    with WidgetsBindingObserver {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    WidgetsBinding.instance.addPostFrameCallback((_) => _refreshTracking());
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _refreshTracking();
  }

  void _refreshTracking() {
    if (!mounted) return;
    unawaited(context.read<SosProvider>().refreshSupportStatus());
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('SOS Tracking'),
      ),
      body: SafeArea(
        top: false,
        child: Consumer<SosProvider>(
          builder: (context, provider, _) => ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
            children: [
              const AppPageIntro(
                icon: Icons.emergency_share_rounded,
                title: 'Live SOS status',
                subtitle:
                    'Track delivery, supporter responses and rescue progress in real time.',
                emergency: true,
              ),
              const SizedBox(height: 18),
              if (provider.isSosActive)
                _ActiveSosSheet(provider: provider)
              else
                const _NoActiveSosSheet(),
            ],
          ),
        ),
      ),
    );
  }
}

class _ActiveSosSheet extends StatelessWidget {
  const _ActiveSosSheet({required this.provider});

  final SosProvider provider;

  @override
  Widget build(BuildContext context) {
    final sos = provider.activeSos;
    final delivered = sos?.serverSosId != null;
    final supporterAccepted = provider.activeSupporterCount > 0;
    return DecoratedBox(
      key: const ValueKey('active-sos-tracking-sheet'),
      decoration: BoxDecoration(
        color: AppPalette.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: AppPalette.border),
      ),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(18, 20, 18, 18),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            _TrackingTimeline(
              syncState: provider.syncState,
              delivered: delivered,
              supporterAccepted: supporterAccepted,
              triggeredAt: sos?.createdAt,
            ),
            if (provider.activeSupporters.isNotEmpty) ...[
              const SizedBox(height: 6),
              _SupporterSection(
                supporters: provider.activeSupporters,
                additionalRequests: provider.activeAdditionalRescueRequests,
              ),
            ],
            if (provider.syncErrorMessage case final error?) ...[
              const SizedBox(height: 18),
              _InlineNotice(
                message: error,
                retrying: provider.syncState == SosSyncState.retryPending,
                onRetry: () => unawaited(
                  context.read<SosProvider>().synchronizePendingRequests(),
                ),
              ),
            ],
            if (provider.locationUpdateError case final error?) ...[
              const SizedBox(height: 12),
              Text(
                error,
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              ),
            ],
            if (provider.supportTrackingError case final error?) ...[
              const SizedBox(height: 12),
              _InlineNotice(
                message: error,
                retrying: !provider.supportTrackingBusy,
                onRetry: () => unawaited(
                  context.read<SosProvider>().refreshSupportStatus(),
                ),
              ),
            ],
            const SizedBox(height: 20),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton.icon(
                    key: const ValueKey('open-active-sos-map'),
                    onPressed: () =>
                        Navigator.pushNamed(context, AppRoutes.map),
                    icon: const Icon(Icons.map_outlined),
                    label: const Text('Open map'),
                  ),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: OutlinedButton.icon(
                    key: const ValueKey('stop-active-sos-from-tracking'),
                    onPressed: provider.isStoppingSos
                        ? null
                        : () => unawaited(
                            confirmAndStopActiveSos(context, provider),
                          ),
                    style: OutlinedButton.styleFrom(
                      foregroundColor: AppPalette.emergency,
                      side: const BorderSide(color: Color(0xFFF2B8B5)),
                    ),
                    icon: provider.isStoppingSos
                        ? const SizedBox.square(
                            dimension: 16,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.stop_circle_outlined),
                    label: Text(
                      provider.isStoppingSos ? 'Stopping...' : 'Stop SOS',
                    ),
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _TrackingTimeline extends StatelessWidget {
  const _TrackingTimeline({
    required this.syncState,
    required this.delivered,
    required this.supporterAccepted,
    required this.triggeredAt,
  });

  final SosSyncState syncState;
  final bool delivered;
  final bool supporterAccepted;
  final DateTime? triggeredAt;

  @override
  Widget build(BuildContext context) {
    final sending = syncState == SosSyncState.syncing;
    final failed = syncState == SosSyncState.permanentFailure;
    final waitingToRetry = syncState == SosSyncState.retryPending;
    return Column(
      children: [
        _TimelineStep(
          state: _TimelineState.done,
          title: 'SOS saved on this device',
          detail: triggeredAt == null
              ? null
              : 'Created at ${_formatTime(triggeredAt!)}',
          showConnector: true,
        ),
        _TimelineStep(
          state: delivered
              ? _TimelineState.done
              : failed
              ? _TimelineState.error
              : _TimelineState.current,
          title: delivered
              ? 'Emergency system received the request'
              : sending
              ? 'Sending SOS to the emergency system'
              : waitingToRetry
              ? 'Waiting to retry sending'
              : failed
              ? 'SOS could not be sent'
              : 'SOS is queued to send',
          showConnector: true,
        ),
        _TimelineStep(
          state: supporterAccepted
              ? _TimelineState.done
              : delivered
              ? _TimelineState.current
              : _TimelineState.pending,
          title: supporterAccepted
              ? 'A community supporter accepted your SOS'
              : 'Finding nearby community supporters',
          showConnector: false,
        ),
      ],
    );
  }
}

class _TimelineStep extends StatelessWidget {
  const _TimelineStep({
    required this.state,
    required this.title,
    required this.showConnector,
    this.detail,
  });

  final _TimelineState state;
  final String title;
  final String? detail;
  final bool showConnector;

  @override
  Widget build(BuildContext context) {
    final color = switch (state) {
      _TimelineState.done => const Color(0xFF2E7D32),
      _TimelineState.current => AppPalette.emergency,
      _TimelineState.error => AppPalette.emergency,
      _TimelineState.pending => AppPalette.border,
    };
    final icon = switch (state) {
      _TimelineState.done => Icons.check_rounded,
      _TimelineState.current => Icons.more_horiz_rounded,
      _TimelineState.error => Icons.close_rounded,
      _TimelineState.pending => null,
    };

    return IntrinsicHeight(
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          SizedBox(
            width: 28,
            child: Column(
              children: [
                Container(
                  width: 22,
                  height: 22,
                  decoration: BoxDecoration(
                    color: state == _TimelineState.pending
                        ? AppPalette.surface
                        : color,
                    shape: BoxShape.circle,
                    border: Border.all(color: color, width: 2),
                  ),
                  alignment: Alignment.center,
                  child: icon == null
                      ? null
                      : Icon(icon, color: Colors.white, size: 14),
                ),
                if (showConnector)
                  Expanded(
                    child: Container(width: 2, color: AppPalette.border),
                  ),
              ],
            ),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Padding(
              padding: const EdgeInsets.only(bottom: 18),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: const TextStyle(
                      color: AppPalette.text,
                      fontSize: 14,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  if (detail case final detail?) ...[
                    const SizedBox(height: 3),
                    Text(
                      detail,
                      style: const TextStyle(
                        color: AppPalette.textMuted,
                        fontSize: 12,
                        height: 1.35,
                      ),
                    ),
                  ],
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _SupporterSection extends StatelessWidget {
  const _SupporterSection({
    required this.supporters,
    required this.additionalRequests,
  });

  final List<SosTrackingSupporter> supporters;
  final List<SosTrackingAdditionalRescueRequest> additionalRequests;

  @override
  Widget build(BuildContext context) {
    final primarySupporters = supporters
        .where((item) => item.additionalRescueRequestId == null)
        .toList(growable: false);
    final requestIds = additionalRequests.map((item) => item.id).toSet();
    final ungroupedReinforcements = supporters
        .where(
          (item) =>
              item.additionalRescueRequestId != null &&
              !requestIds.contains(item.additionalRescueRequestId),
        )
        .toList(growable: false);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            const Text(
              'Supporters responding',
              style: TextStyle(
                color: AppPalette.text,
                fontSize: 16,
                fontWeight: FontWeight.w700,
              ),
            ),
            Text(
              '${supporters.length} responding',
              key: const ValueKey('active-supporter-count'),
              style: const TextStyle(
                color: AppPalette.textMuted,
                fontSize: 12,
                fontWeight: FontWeight.w600,
              ),
            ),
          ],
        ),
        if (primarySupporters.isNotEmpty) ...[
          const SizedBox(height: 14),
          _SupporterGroupLabel(
            title: 'Primary support',
            detail: '${primarySupporters.length} assigned',
          ),
          const SizedBox(height: 8),
          ..._supporterCards(primarySupporters),
        ],
        for (final request in additionalRequests)
          ..._reinforcementGroup(request),
        if (ungroupedReinforcements.isNotEmpty) ...[
          const SizedBox(height: 16),
          _SupporterGroupLabel(
            title: 'Additional support',
            detail: '${ungroupedReinforcements.length} assigned',
          ),
          const SizedBox(height: 8),
          ..._supporterCards(ungroupedReinforcements),
        ],
      ],
    );
  }

  static List<Widget> _supporterCards(List<SosTrackingSupporter> group) => [
    for (var index = 0; index < group.length; index++) ...[
      _SupporterCard(supporter: group[index]),
      if (index != group.length - 1) const SizedBox(height: 10),
    ],
  ];

  List<Widget> _reinforcementGroup(SosTrackingAdditionalRescueRequest request) {
    final requestSupporters = supporters
        .where((item) => item.additionalRescueRequestId == request.id)
        .toList(growable: false);
    return [
      const SizedBox(height: 16),
      _ReinforcementSummary(request: request),
      if (requestSupporters.isNotEmpty) ...[
        const SizedBox(height: 8),
        ..._supporterCards(requestSupporters),
      ],
    ];
  }
}

class _SupporterGroupLabel extends StatelessWidget {
  const _SupporterGroupLabel({required this.title, required this.detail});

  final String title;
  final String detail;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisAlignment: MainAxisAlignment.spaceBetween,
    children: [
      Text(
        title,
        style: const TextStyle(
          color: AppPalette.text,
          fontSize: 13,
          fontWeight: FontWeight.w700,
        ),
      ),
      Text(
        detail,
        style: const TextStyle(color: AppPalette.textMuted, fontSize: 12),
      ),
    ],
  );
}

class _ReinforcementSummary extends StatelessWidget {
  const _ReinforcementSummary({required this.request});

  final SosTrackingAdditionalRescueRequest request;

  @override
  Widget build(BuildContext context) => Container(
    key: ValueKey('reinforcement-progress-${request.id}'),
    padding: const EdgeInsets.all(12),
    decoration: BoxDecoration(
      color: AppPalette.surfaceMuted,
      borderRadius: BorderRadius.circular(8),
    ),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            const Text(
              'Reinforcement',
              style: TextStyle(
                color: AppPalette.text,
                fontSize: 13,
                fontWeight: FontWeight.w700,
              ),
            ),
            Text(
              '${request.acceptedSupporterCount}/${request.requestedSupporterCount} assigned',
              style: const TextStyle(
                color: AppPalette.text,
                fontSize: 12,
                fontWeight: FontWeight.w700,
              ),
            ),
          ],
        ),
        const SizedBox(height: 5),
        Text(
          request.reason,
          style: const TextStyle(
            color: AppPalette.textMuted,
            fontSize: 12,
            height: 1.35,
          ),
        ),
      ],
    ),
  );
}

class _SupporterCard extends StatefulWidget {
  const _SupporterCard({required this.supporter});

  final SosTrackingSupporter supporter;

  @override
  State<_SupporterCard> createState() => _SupporterCardState();
}

class _SupporterCardState extends State<_SupporterCard> {
  Timer? _enableReport;

  DateTime? get _reportAvailableAt {
    final supporter = widget.supporter;
    if (!const [
      'accepted',
      'en_route',
      'arrived',
      'reserved',
      'pending_review',
      'completed',
      'cancelled',
    ].contains(supporter.status)) {
      return null;
    }
    return supporter.respondedAt?.add(const Duration(minutes: 3));
  }

  @override
  void initState() {
    super.initState();
    _scheduleReportAvailability();
  }

  @override
  void didUpdateWidget(covariant _SupporterCard oldWidget) {
    super.didUpdateWidget(oldWidget);
    _scheduleReportAvailability();
  }

  void _scheduleReportAvailability() {
    _enableReport?.cancel();
    final remaining = _reportAvailableAt?.difference(DateTime.now());
    if (remaining != null && remaining > Duration.zero) {
      _enableReport = Timer(remaining, () => setState(() {}));
    }
  }

  @override
  void dispose() {
    _enableReport?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final supporter = widget.supporter;
    final reportAvailableAt = _reportAvailableAt;
    final canReport =
        reportAvailableAt != null && !reportAvailableAt.isAfter(DateTime.now());
    final phone = supporter.supporterPhoneNumber?.trim();
    return Container(
      key: ValueKey('tracking-supporter-${supporter.rescueRequestId}'),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: AppPalette.surfaceMuted,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Row(
        children: [
          _SupporterAvatar(supporter: supporter),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  supporter.supporterName,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    color: AppPalette.text,
                    fontSize: 14,
                    fontWeight: FontWeight.w700,
                  ),
                ),
                const SizedBox(height: 3),
                Text(
                  phone?.isNotEmpty == true ? phone! : 'Phone unavailable',
                  style: const TextStyle(
                    color: AppPalette.textMuted,
                    fontSize: 12,
                  ),
                ),
                const SizedBox(height: 7),
                _SupporterStatus(status: supporter.status),
                if (reportAvailableAt != null) ...[
                  TextButton(
                    key: ValueKey(
                      'report-supporter-${supporter.rescueRequestId}',
                    ),
                    onPressed: canReport
                        ? () => openUserReport(
                            context,
                            ReportTarget(
                              type: 'supporter',
                              id: supporter.rescueRequestId,
                              name: supporter.supporterName,
                            ),
                          )
                        : null,
                    child: const Text('Report supporter'),
                  ),
                  if (!canReport)
                    const Text(
                      'Available 3 minutes after acceptance.',
                      style: TextStyle(
                        color: AppPalette.textMuted,
                        fontSize: 12,
                      ),
                    ),
                ],
              ],
            ),
          ),
          if (phone?.isNotEmpty == true) ...[
            const SizedBox(width: 10),
            OutlinedButton(
              key: ValueKey('call-supporter-${supporter.rescueRequestId}'),
              onPressed: () => _callSupporter(context, phone!),
              child: const Text('Call'),
            ),
          ],
        ],
      ),
    );
  }
}

class _SupporterAvatar extends StatelessWidget {
  const _SupporterAvatar({required this.supporter});

  final SosTrackingSupporter supporter;

  @override
  Widget build(BuildContext context) {
    final source = Uri.tryParse(supporter.supporterAvatarUrl?.trim() ?? '');
    final validSource =
        source != null && (source.scheme == 'http' || source.scheme == 'https');
    final fallback = _initials(supporter.supporterName);
    Widget fallbackWidget() => ColoredBox(
      color: Theme.of(context).colorScheme.primaryContainer,
      child: Center(
        child: Text(
          fallback,
          style: TextStyle(
            color: Theme.of(context).colorScheme.onPrimaryContainer,
            fontWeight: FontWeight.w700,
          ),
        ),
      ),
    );

    return ClipOval(
      child: SizedBox.square(
        dimension: 50,
        child: validSource
            ? Image.network(
                source.toString(),
                fit: BoxFit.cover,
                errorBuilder: (_, _, _) => fallbackWidget(),
              )
            : fallbackWidget(),
      ),
    );
  }
}

class _SupporterStatus extends StatelessWidget {
  const _SupporterStatus({required this.status});

  final String status;

  @override
  Widget build(BuildContext context) {
    final normalized = status.toLowerCase();
    final (background, foreground) = switch (normalized) {
      'arrived' => (const Color(0xFFDFF3E3), const Color(0xFF1F642F)),
      'en_route' => (const Color(0xFFE7F0FF), const Color(0xFF274F82)),
      _ => (const Color(0xFFFFF3D8), const Color(0xFF795B22)),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(6),
      ),
      child: Text(
        _supporterStatusLabel(normalized),
        style: TextStyle(
          color: foreground,
          fontSize: 11,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
  }
}

Future<void> _callSupporter(BuildContext context, String phone) async {
  try {
    final opened = await launchUrl(
      Uri(scheme: 'tel', path: phone),
      mode: LaunchMode.externalApplication,
    );
    if (!opened && context.mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Unable to open the phone app.')),
      );
    }
  } catch (_) {
    if (!context.mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(content: Text('Unable to open the phone app.')),
    );
  }
}

class _InlineNotice extends StatelessWidget {
  const _InlineNotice({
    required this.message,
    required this.retrying,
    required this.onRetry,
  });

  final String message;
  final bool retrying;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.fromLTRB(14, 12, 8, 12),
    decoration: BoxDecoration(
      color: const Color(0xFFFFF7E6),
      borderRadius: BorderRadius.circular(8),
      border: Border.all(color: const Color(0xFFF2D39A)),
    ),
    child: Row(
      children: [
        const Icon(
          Icons.cloud_off_outlined,
          size: 19,
          color: Color(0xFF795B22),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Text(
            message,
            style: const TextStyle(
              color: Color(0xFF5F481C),
              fontSize: 12,
              height: 1.35,
            ),
          ),
        ),
        TextButton(
          onPressed: retrying ? onRetry : null,
          child: const Text('Retry'),
        ),
      ],
    ),
  );
}

class _NoActiveSosSheet extends StatelessWidget {
  const _NoActiveSosSheet();

  @override
  Widget build(BuildContext context) => DecoratedBox(
    key: const ValueKey('no-active-sos-tracking-sheet'),
    decoration: BoxDecoration(
      color: AppPalette.surface,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: AppPalette.border),
    ),
    child: Padding(
      padding: const EdgeInsets.fromLTRB(22, 28, 22, 24),
      child: Column(
        children: [
          const Icon(
            Icons.shield_outlined,
            size: 40,
            color: AppPalette.primaryDark,
          ),
          const SizedBox(height: 16),
          const Text(
            'No active SOS request',
            textAlign: TextAlign.center,
            style: TextStyle(
              color: AppPalette.text,
              fontSize: 20,
              fontWeight: FontWeight.w700,
            ),
          ),
          const SizedBox(height: 8),
          const Text(
            'After you activate SOS, delivery progress and responder search status will appear here.',
            textAlign: TextAlign.center,
            style: TextStyle(
              color: AppPalette.textMuted,
              fontSize: 14,
              height: 1.45,
            ),
          ),
          const SizedBox(height: 22),
          OutlinedButton(
            onPressed: () => Navigator.maybePop(context),
            child: const Text('Back to home'),
          ),
        ],
      ),
    ),
  );
}

enum _TimelineState { done, current, pending, error }

String _formatTime(DateTime value) {
  final local = value.toLocal();
  final hour = local.hour.toString().padLeft(2, '0');
  final minute = local.minute.toString().padLeft(2, '0');
  return '$hour:$minute';
}

String _initials(String value) {
  final parts = value
      .trim()
      .split(RegExp(r'\s+'))
      .where((part) => part.isNotEmpty);
  final letters = parts.take(2).map((part) => part[0].toUpperCase()).join();
  return letters.isEmpty ? 'S' : letters;
}

String _supporterStatusLabel(String status) => switch (status) {
  'en_route' => 'On the way',
  'arrived' => 'Arrived',
  'reserved' => 'Waiting for your confirmation',
  'pending_review' => 'Support completed',
  _ => 'Accepted',
};
