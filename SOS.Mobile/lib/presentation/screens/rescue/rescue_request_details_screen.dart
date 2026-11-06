import 'package:flutter/material.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/rescue_model.dart';
import '../../../providers/rescue_provider.dart';
import 'package:provider/provider.dart';

class RescueRequestDetailsScreen extends StatefulWidget {
  const RescueRequestDetailsScreen({super.key, required this.detail});

  final RescueDetail? detail;

  @override
  State<RescueRequestDetailsScreen> createState() =>
      _RescueRequestDetailsScreenState();
}

class _RescueRequestDetailsScreenState
    extends State<RescueRequestDetailsScreen> {
  bool _requestingAdditionalSupport = false;

  @override
  Widget build(BuildContext context) {
    final rescue = widget.detail;
    return Scaffold(
      appBar: AppBar(title: const Text('View Rescue Request Details')),
      body: rescue == null
          ? const _UnavailableDetail()
          : ListView(
              padding: const EdgeInsets.fromLTRB(20, 20, 20, 32),
              children: [
                _SituationHeader(detail: rescue),
                const SizedBox(height: 24),
                _DetailSection(
                  title: 'Situation',
                  child: Text(
                    rescue.message.trim().isEmpty
                        ? 'No additional message was provided.'
                        : rescue.message,
                    style: Theme.of(
                      context,
                    ).textTheme.bodyLarge?.copyWith(height: 1.5),
                  ),
                ),
                const SizedBox(height: 16),
                _DetailSection(
                  title: 'Exact SOS location',
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      SelectableText(
                        '${rescue.latitude.toStringAsFixed(5)}, ${rescue.longitude.toStringAsFixed(5)}',
                        style: Theme.of(context).textTheme.titleMedium
                            ?.copyWith(
                              fontWeight: FontWeight.w700,
                              fontFeatures: const [
                                FontFeature.tabularFigures(),
                              ],
                            ),
                      ),
                      const SizedBox(height: 6),
                      Text(
                        _locationNote(rescue),
                        style: Theme.of(context).textTheme.bodySmall?.copyWith(
                          color: Theme.of(context).colorScheme.onSurfaceVariant,
                          height: 1.4,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 16),
                _DetailSection(
                  title: 'Response timeline',
                  child: Column(
                    children: [
                      _TimelineRow(
                        label: 'SOS received',
                        value: _formatDateTime(rescue.triggeredAt),
                      ),
                      const SizedBox(height: 12),
                      _TimelineRow(
                        label: 'Support accepted',
                        value: _formatDateTime(
                          rescue.respondedAt ?? rescue.assignedAt,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 24),
                if (_canRequestAdditionalSupport(rescue)) ...[
                  OutlinedButton.icon(
                    key: const ValueKey('create-additional-rescue-request'),
                    onPressed: _requestingAdditionalSupport
                        ? null
                        : () => _requestAdditionalSupport(rescue),
                    icon: _requestingAdditionalSupport
                        ? const SizedBox.square(
                            dimension: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.group_add_outlined),
                    label: Text(
                      _requestingAdditionalSupport
                          ? 'Sending request...'
                          : 'Create rescue request',
                    ),
                    style: OutlinedButton.styleFrom(
                      minimumSize: const Size.fromHeight(48),
                    ),
                  ),
                  const SizedBox(height: 12),
                ],
                FilledButton.icon(
                  key: const ValueKey('open-rescue-detail-map'),
                  onPressed: () => Navigator.pushNamed(context, AppRoutes.map),
                  icon: const Icon(Icons.map_outlined),
                  label: const Text('Open exact location on map'),
                  style: FilledButton.styleFrom(
                    minimumSize: const Size.fromHeight(48),
                  ),
                ),
              ],
            ),
    );
  }

  Future<void> _requestAdditionalSupport(RescueDetail rescue) async {
    final audience = await showModalBottomSheet<String>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (context) => const _AdditionalSupportSheet(),
    );
    if (audience == null || !mounted) return;

    setState(() => _requestingAdditionalSupport = true);
    try {
      final result = await context
          .read<RescueProvider>()
          .createAdditionalRequest(rescue.rescueRequestId, audience);
      if (!mounted) return;
      final message = result.recipientCount == 0
          ? 'Request recorded, but no additional responders are currently available.'
          : _successMessage(result);
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(message)));
    } catch (_) {
      if (!mounted) return;
      final provider = context.read<RescueProvider>();
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            provider.additionalRequestError ??
                'Unable to request additional rescue support.',
          ),
        ),
      );
    } finally {
      if (mounted) setState(() => _requestingAdditionalSupport = false);
    }
  }

  String _successMessage(AdditionalRescueRequestResult result) {
    final recipients = <String>[];
    if (result.supporterRecipientCount > 0) {
      recipients.add('${result.supporterRecipientCount} supporter(s)');
    }
    if (result.dispatcherRecipientCount > 0) {
      recipients.add('${result.dispatcherRecipientCount} dispatcher(s)');
    }
    return 'Additional rescue request sent to ${recipients.join(' and ')}.';
  }
}

class _AdditionalSupportSheet extends StatelessWidget {
  const _AdditionalSupportSheet();

  @override
  Widget build(BuildContext context) => SafeArea(
    child: SingleChildScrollView(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(20, 4, 20, 20),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Create rescue request',
              style: Theme.of(
                context,
              ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 8),
            Text(
              'Ask for more help on this active rescue. Personal details remain protected until another supporter accepts.',
              style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                color: Theme.of(context).colorScheme.onSurfaceVariant,
                height: 1.45,
              ),
            ),
            const SizedBox(height: 16),
            _AudienceTile(
              key: const ValueKey('additional-audience-supporters'),
              icon: Icons.people_outline,
              title: 'Other nearby supporters',
              subtitle: 'Notify available supporters within the rescue area.',
              value: 'supporters',
            ),
            _AudienceTile(
              key: const ValueKey('additional-audience-dispatcher'),
              icon: Icons.support_agent_outlined,
              title: 'Dispatcher',
              subtitle: 'Ask an active Dispatcher to coordinate more help.',
              value: 'dispatcher',
            ),
            _AudienceTile(
              key: const ValueKey('additional-audience-both'),
              icon: Icons.campaign_outlined,
              title: 'Supporters and Dispatcher',
              subtitle: 'Send the request to both response groups.',
              value: 'both',
            ),
          ],
        ),
      ),
    ),
  );
}

class _AudienceTile extends StatelessWidget {
  const _AudienceTile({
    super.key,
    required this.icon,
    required this.title,
    required this.subtitle,
    required this.value,
  });

  final IconData icon;
  final String title;
  final String subtitle;
  final String value;

  @override
  Widget build(BuildContext context) => ListTile(
    contentPadding: EdgeInsets.zero,
    leading: Icon(icon),
    title: Text(title),
    subtitle: Text(subtitle),
    trailing: const Icon(Icons.chevron_right),
    onTap: () => Navigator.pop(context, value),
  );
}

class _SituationHeader extends StatelessWidget {
  const _SituationHeader({required this.detail});

  final RescueDetail detail;

  @override
  Widget build(BuildContext context) => DecoratedBox(
    decoration: BoxDecoration(
      color: detail.dangerLevel.toLowerCase() == 'high'
          ? AppPalette.emergencySoft
          : Theme.of(context).colorScheme.surfaceContainerLow,
      borderRadius: BorderRadius.circular(16),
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
                  detail.requesterName,
                  style: Theme.of(context).textTheme.headlineSmall?.copyWith(
                    fontWeight: FontWeight.w700,
                  ),
                ),
              ),
              _StatusLabel(value: detail.dangerLevel, danger: true),
            ],
          ),
          const SizedBox(height: 10),
          Text(
            'You are assigned to this SOS request. Use the verified details below to respond safely.',
            style: Theme.of(context).textTheme.bodyMedium?.copyWith(
              color: Theme.of(context).colorScheme.onSurfaceVariant,
              height: 1.45,
            ),
          ),
          const SizedBox(height: 14),
          _StatusLabel(value: detail.supportStatus),
        ],
      ),
    ),
  );
}

class _DetailSection extends StatelessWidget {
  const _DetailSection({required this.title, required this.child});

  final String title;
  final Widget child;

  @override
  Widget build(BuildContext context) => DecoratedBox(
    decoration: BoxDecoration(
      color: Theme.of(context).colorScheme.surface,
      border: Border.all(color: const Color(0xFFE3E8DF)),
      borderRadius: BorderRadius.circular(16),
    ),
    child: Padding(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            title,
            style: Theme.of(
              context,
            ).textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
          ),
          const SizedBox(height: 12),
          child,
        ],
      ),
    ),
  );
}

class _TimelineRow extends StatelessWidget {
  const _TimelineRow({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Row(
    children: [
      Expanded(child: Text(label)),
      const SizedBox(width: 16),
      Text(
        value,
        textAlign: TextAlign.end,
        style: Theme.of(context).textTheme.bodyMedium?.copyWith(
          color: Theme.of(context).colorScheme.onSurfaceVariant,
          fontFeatures: const [FontFeature.tabularFigures()],
        ),
      ),
    ],
  );
}

class _StatusLabel extends StatelessWidget {
  const _StatusLabel({required this.value, this.danger = false});

  final String value;
  final bool danger;

  @override
  Widget build(BuildContext context) {
    final normalized = value.toLowerCase();
    final isDanger =
        danger && (normalized == 'high' || normalized == 'critical');
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 5),
      decoration: BoxDecoration(
        color: isDanger
            ? const Color(0xFFFFDAD6)
            : Theme.of(context).colorScheme.surfaceContainerHighest,
        borderRadius: BorderRadius.circular(6),
      ),
      child: Text(
        _readable(value),
        style: TextStyle(
          color: isDanger
              ? AppPalette.emergency
              : Theme.of(context).colorScheme.onSurfaceVariant,
          fontSize: 12,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
  }
}

class _UnavailableDetail extends StatelessWidget {
  const _UnavailableDetail();

  @override
  Widget build(BuildContext context) => Center(
    child: Padding(
      padding: const EdgeInsets.all(24),
      child: Text(
        'These protected rescue details are unavailable. Return to Rescue and try again.',
        textAlign: TextAlign.center,
        style: Theme.of(context).textTheme.bodyLarge?.copyWith(height: 1.5),
      ),
    ),
  );
}

String _locationNote(RescueDetail detail) {
  final accuracy = detail.locationAccuracyM;
  final accuracyText = accuracy == null
      ? 'Accuracy unavailable'
      : 'Accuracy about ${accuracy.round()} m';
  return '$accuracyText · updated ${_formatDateTime(detail.locationCapturedAt)}';
}

String _formatDateTime(DateTime value) {
  final local = value.toLocal();
  String two(int number) => number.toString().padLeft(2, '0');
  return '${two(local.day)}/${two(local.month)}/${local.year} ${two(local.hour)}:${two(local.minute)}';
}

String _readable(String value) {
  final words = value.trim().replaceAll('_', ' ');
  if (words.isEmpty) return 'Unknown';
  return '${words[0].toUpperCase()}${words.substring(1)}';
}

bool _canRequestAdditionalSupport(RescueDetail detail) {
  final rescueStatus = detail.supportStatus.toLowerCase();
  final sosStatus = detail.sosStatus.toLowerCase();
  return (sosStatus == 'pending' || sosStatus == 'active') &&
      (rescueStatus == 'accepted' ||
          rescueStatus == 'en_route' ||
          rescueStatus == 'arrived');
}
