import 'dart:async';

import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/sos_model.dart';
import '../../../providers/sos_provider.dart';
import '../../components/sos_close_dialog.dart';

class SosTrackingScreen extends StatelessWidget {
  const SosTrackingScreen({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('SOS Tracking')),
      body: SafeArea(
        top: false,
        child: Consumer<SosProvider>(
          builder: (context, provider, _) => ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
            children: [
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
    final delivered =
        sos?.serverSosId != null || provider.syncState == SosSyncState.success;
    final supporterAccepted = provider.activeSupporterCount > 0;
    final status = _TrackingStatus.from(
      provider,
      delivered: delivered,
      supporterAccepted: supporterAccepted,
    );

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
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Active SOS request',
                        style: TextStyle(
                          color: AppPalette.text,
                          fontSize: 20,
                          fontWeight: FontWeight.w700,
                          letterSpacing: -.3,
                        ),
                      ),
                      SizedBox(height: 4),
                      Text(
                        'Keep your phone nearby while help is being contacted.',
                        style: TextStyle(
                          color: AppPalette.textMuted,
                          fontSize: 13,
                          height: 1.4,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 12),
                const _ActiveBadge(),
              ],
            ),
            const SizedBox(height: 22),
            _CurrentFinding(status: status),
            const SizedBox(height: 24),
            _TrackingTimeline(
              syncState: provider.syncState,
              delivered: delivered,
              supporterAccepted: supporterAccepted,
              supporterCount: provider.activeSupporterCount,
              supporterName: provider.latestSupporterName,
              triggeredAt: sos?.createdAt,
            ),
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
            const SizedBox(height: 24),
            _RequestDetails(sos: sos, syncState: provider.syncState),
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

class _ActiveBadge extends StatelessWidget {
  const _ActiveBadge();

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
    decoration: BoxDecoration(
      color: const Color(0xFFFFECEB),
      borderRadius: BorderRadius.circular(999),
    ),
    child: const Text(
      'Active',
      style: TextStyle(
        color: AppPalette.emergency,
        fontSize: 12,
        fontWeight: FontWeight.w700,
      ),
    ),
  );
}

class _CurrentFinding extends StatelessWidget {
  const _CurrentFinding({required this.status});

  final _TrackingStatus status;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: status.background,
      borderRadius: BorderRadius.circular(12),
    ),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(status.icon, color: status.foreground, size: 22),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                status.title,
                style: TextStyle(
                  color: status.foreground,
                  fontSize: 16,
                  fontWeight: FontWeight.w700,
                ),
              ),
              const SizedBox(height: 4),
              Text(
                status.message,
                style: const TextStyle(
                  color: AppPalette.text,
                  fontSize: 13,
                  height: 1.4,
                ),
              ),
            ],
          ),
        ),
      ],
    ),
  );
}

class _TrackingTimeline extends StatelessWidget {
  const _TrackingTimeline({
    required this.syncState,
    required this.delivered,
    required this.supporterAccepted,
    required this.supporterCount,
    required this.supporterName,
    required this.triggeredAt,
  });

  final SosSyncState syncState;
  final bool delivered;
  final bool supporterAccepted;
  final int supporterCount;
  final String? supporterName;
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
              ? 'Your request is protected for retry.'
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
          detail: delivered
              ? 'The request can now be dispatched to eligible responders.'
              : 'The app keeps the request and will not discard it.',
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
          detail: supporterAccepted
              ? supporterName != null
                    ? '$supporterName is responding. $supporterCount supporter${supporterCount == 1 ? '' : 's'} accepted so far.'
                    : '$supporterCount supporter${supporterCount == 1 ? '' : 's'} accepted and ${supporterCount == 1 ? 'is' : 'are'} responding.'
              : delivered
              ? 'Waiting for an eligible supporter to respond.'
              : 'This begins after the server accepts your SOS.',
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
    required this.detail,
    required this.showConnector,
  });

  final _TimelineState state;
  final String title;
  final String detail;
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
              ),
            ),
          ),
        ],
      ),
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

class _RequestDetails extends StatelessWidget {
  const _RequestDetails({required this.sos, required this.syncState});

  final SosModel? sos;
  final SosSyncState syncState;

  @override
  Widget build(BuildContext context) {
    final shortcut = sos?.settingsSnapshot['shortcut'] as String?;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Text(
          'Request details',
          style: TextStyle(
            color: AppPalette.text,
            fontSize: 16,
            fontWeight: FontWeight.w700,
          ),
        ),
        const SizedBox(height: 10),
        _DetailRow(label: 'Delivery', value: _syncLabel(syncState)),
        _DetailRow(
          label: 'Location captured',
          value: sos == null ? '—' : _formatTime(sos!.locationCapturedAt),
        ),
        if (shortcut != null && shortcut.trim().isNotEmpty)
          _DetailRow(label: 'Shortcut', value: shortcut),
        _DetailRow(
          label: 'Request ID',
          value: sos == null ? '—' : _shortId(sos!.id),
          isLast: true,
        ),
      ],
    );
  }
}

class _DetailRow extends StatelessWidget {
  const _DetailRow({
    required this.label,
    required this.value,
    this.isLast = false,
  });

  final String label;
  final String value;
  final bool isLast;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(vertical: 10),
    decoration: BoxDecoration(
      border: isLast
          ? null
          : const Border(bottom: BorderSide(color: AppPalette.border)),
    ),
    child: Row(
      children: [
        Expanded(
          child: Text(
            label,
            style: const TextStyle(color: AppPalette.textMuted, fontSize: 13),
          ),
        ),
        const SizedBox(width: 16),
        Flexible(
          child: Text(
            value,
            textAlign: TextAlign.right,
            style: const TextStyle(
              color: AppPalette.text,
              fontSize: 13,
              fontWeight: FontWeight.w600,
              fontFeatures: [FontFeature.tabularFigures()],
            ),
          ),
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

class _TrackingStatus {
  const _TrackingStatus({
    required this.title,
    required this.message,
    required this.icon,
    required this.foreground,
    required this.background,
  });

  final String title;
  final String message;
  final IconData icon;
  final Color foreground;
  final Color background;

  factory _TrackingStatus.from(
    SosProvider provider, {
    required bool delivered,
    required bool supporterAccepted,
  }) {
    if (provider.syncState == SosSyncState.permanentFailure) {
      return const _TrackingStatus(
        title: 'Action required',
        message:
            'The SOS is safe on this device but the server rejected it. Review the error below.',
        icon: Icons.error_outline_rounded,
        foreground: AppPalette.emergency,
        background: Color(0xFFFFECEB),
      );
    }
    if (provider.syncState == SosSyncState.retryPending) {
      return const _TrackingStatus(
        title: 'Waiting for connection',
        message:
            'The app will retry automatically and keep the SOS stored on this device.',
        icon: Icons.cloud_off_outlined,
        foreground: Color(0xFF795B22),
        background: Color(0xFFFFF7E6),
      );
    }
    if (!delivered) {
      return const _TrackingStatus(
        title: 'Sending your SOS',
        message:
            'Keep the app connected while the request is delivered to the emergency system.',
        icon: Icons.cloud_upload_outlined,
        foreground: AppPalette.primaryDark,
        background: AppPalette.surfaceMuted,
      );
    }
    if (supporterAccepted) {
      final count = provider.activeSupporterCount;
      final name = provider.latestSupporterName;
      return _TrackingStatus(
        title: 'Support is on the way',
        message: name != null
            ? '$name accepted your SOS. Keep your phone nearby so they can reach you.'
            : '$count community supporter${count == 1 ? '' : 's'} accepted your SOS. Keep your phone nearby.',
        icon: Icons.verified_outlined,
        foreground: const Color(0xFF2E641F),
        background: AppPalette.surfaceMuted,
      );
    }
    return const _TrackingStatus(
      title: 'Finding nearby help',
      message:
          'The emergency system received your SOS and is notifying eligible supporters.',
      icon: Icons.radar_rounded,
      foreground: Color(0xFF2E641F),
      background: AppPalette.surfaceMuted,
    );
  }
}

String _formatTime(DateTime value) {
  final local = value.toLocal();
  final hour = local.hour.toString().padLeft(2, '0');
  final minute = local.minute.toString().padLeft(2, '0');
  return '$hour:$minute';
}

String _shortId(String id) => id.length <= 8 ? id : id.substring(id.length - 8);

String _syncLabel(SosSyncState state) => switch (state) {
  SosSyncState.idle => 'Saved',
  SosSyncState.pending => 'Queued',
  SosSyncState.syncing => 'Sending',
  SosSyncState.success => 'Delivered',
  SosSyncState.retryPending => 'Retry pending',
  SosSyncState.permanentFailure => 'Failed',
};
