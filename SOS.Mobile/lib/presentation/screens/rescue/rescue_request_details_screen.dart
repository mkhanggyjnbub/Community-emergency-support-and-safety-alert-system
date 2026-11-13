import 'dart:io';

import 'package:flutter/material.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/location_model.dart';
import '../../../models/rescue_model.dart';
import '../../../providers/rescue_provider.dart';
import '../../../services/rescue_completion_photo_service.dart';
import 'package:provider/provider.dart';
import 'package:url_launcher/url_launcher.dart';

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
  bool _submittingCompletion = false;
  bool _completionSubmitted = false;
  final RescueCompletionPhotoService _completionPhoto =
      RescueCompletionPhotoService();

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
                if (rescue.requesterPhoneNumber?.trim().isNotEmpty == true) ...[
                  const SizedBox(height: 16),
                  _DetailSection(
                    title: 'Customer contact',
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        SelectableText(
                          rescue.requesterPhoneNumber!.trim(),
                          style: Theme.of(context).textTheme.titleMedium
                              ?.copyWith(fontWeight: FontWeight.w700),
                        ),
                        const SizedBox(height: 12),
                        OutlinedButton.icon(
                          key: const ValueKey('call-rescue-customer'),
                          onPressed: () => _callCustomer(rescue),
                          icon: const Icon(Icons.phone_outlined),
                          label: const Text('Call now'),
                        ),
                      ],
                    ),
                  ),
                ],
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
                      const SizedBox(height: 12),
                      _TimelineRow(
                        label: 'Location updated',
                        value: _formatDateTime(rescue.locationCapturedAt),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 24),
                if (_hasCompletionState(rescue) || _completionSubmitted) ...[
                  _CompletionStateCard(
                    status: _completionSubmitted
                        ? 'pending_review'
                        : rescue.supportStatus,
                    note: rescue.reviewNote,
                  ),
                  const SizedBox(height: 12),
                ],
                if (_canSubmitCompletion(rescue) && !_completionSubmitted) ...[
                  FilledButton.icon(
                    key: const ValueKey('submit-rescue-completion'),
                    onPressed: _submittingCompletion
                        ? null
                        : () => _submitCompletion(rescue),
                    icon: _submittingCompletion
                        ? const SizedBox.square(
                            dimension: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.camera_alt_outlined),
                    label: Text(
                      _submittingCompletion
                          ? 'Submitting...'
                          : 'Complete support with photo',
                    ),
                    style: FilledButton.styleFrom(
                      minimumSize: const Size.fromHeight(48),
                    ),
                  ),
                  const SizedBox(height: 12),
                ],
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
                          : 'Create Additional Rescue Request',
                    ),
                    style: OutlinedButton.styleFrom(
                      minimumSize: const Size.fromHeight(48),
                    ),
                  ),
                  const SizedBox(height: 12),
                ],
                FilledButton.icon(
                  key: const ValueKey('open-rescue-detail-map'),
                  onPressed: () => _openDirections(rescue),
                  icon: const Icon(Icons.directions_outlined),
                  label: const Text('Get directions to SOS location'),
                  style: FilledButton.styleFrom(
                    minimumSize: const Size.fromHeight(48),
                  ),
                ),
              ],
            ),
    );
  }

  Future<void> _openDirections(RescueDetail rescue) async {
    await Navigator.pushNamed(
      context,
      AppRoutes.map,
      arguments: LocationDetail(
        display: 'SOS location for ${rescue.requesterName}',
        name: 'SOS location',
        address: 'Emergency location shared by the Customer',
        street: '',
        ward: '',
        district: '',
        city: '',
        latitude: rescue.latitude,
        longitude: rescue.longitude,
      ),
    );
  }

  Future<void> _callCustomer(RescueDetail rescue) async {
    final phone = rescue.requesterPhoneNumber?.trim();
    if (phone == null || phone.isEmpty) return;
    try {
      final opened = await launchUrl(
        Uri(scheme: 'tel', path: phone),
        mode: LaunchMode.externalApplication,
      );
      if (!opened && mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Unable to open the phone app.')),
        );
      }
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Unable to open the phone app.')),
      );
    }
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

  Future<void> _submitCompletion(RescueDetail rescue) async {
    final imagePath = await _completionPhoto.capture();
    if (imagePath == null || !mounted) return;
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Confirm support completion'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            ClipRRect(
              borderRadius: BorderRadius.circular(12),
              child: Image.file(
                File(imagePath),
                height: 220,
                width: double.infinity,
                fit: BoxFit.cover,
              ),
            ),
            const SizedBox(height: 12),
            const Text(
              'This photo will be sent to a Dispatcher for review. Points are awarded only after approval.',
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Retake'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Submit'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;

    setState(() => _submittingCompletion = true);
    try {
      await context.read<RescueProvider>().submitCompletion(
        rescue.rescueRequestId,
        imagePath,
      );
      if (!mounted) return;
      setState(() => _completionSubmitted = true);
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Completion submitted and waiting for Dispatcher review.',
          ),
        ),
      );
    } catch (_) {
      if (!mounted) return;
      final provider = context.read<RescueProvider>();
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            provider.completionError ?? 'Unable to submit rescue completion.',
          ),
        ),
      );
    } finally {
      if (mounted) setState(() => _submittingCompletion = false);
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
              'Create Additional Rescue Request',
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

class _CompletionStateCard extends StatelessWidget {
  const _CompletionStateCard({required this.status, this.note});

  final String status;
  final String? note;

  @override
  Widget build(BuildContext context) {
    final normalized = status.toLowerCase();
    final (icon, title, message) = switch (normalized) {
      'completed' => (
        Icons.check_circle_outline,
        'Completion approved',
        'Your rescue was verified and support points were awarded.',
      ),
      'rejected' => (
        Icons.error_outline,
        'Completion rejected',
        note?.trim().isNotEmpty == true
            ? note!.trim()
            : 'The Dispatcher could not verify this completion.',
      ),
      _ => (
        Icons.hourglass_top,
        'Waiting for review',
        'A Dispatcher will verify the photo, time, location, and rescue history.',
      ),
    };
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(icon),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: Theme.of(context).textTheme.titleMedium?.copyWith(
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  const SizedBox(height: 4),
                  Text(message),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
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
              _RequesterAvatar(detail: detail),
              const SizedBox(width: 14),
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

class _RequesterAvatar extends StatelessWidget {
  const _RequesterAvatar({required this.detail});

  final RescueDetail detail;

  @override
  Widget build(BuildContext context) {
    final source = Uri.tryParse(detail.requesterAvatarUrl?.trim() ?? '');
    final fallback = _requesterInitials(detail.requesterName);
    Widget fallbackWidget() => ColoredBox(
      color: Theme.of(context).colorScheme.primaryContainer,
      child: Center(
        child: Text(
          fallback,
          style: Theme.of(context).textTheme.titleMedium?.copyWith(
            color: Theme.of(context).colorScheme.onPrimaryContainer,
            fontWeight: FontWeight.w700,
          ),
        ),
      ),
    );

    final validSource =
        source != null && (source.scheme == 'http' || source.scheme == 'https');
    return ClipOval(
      key: const ValueKey('rescue-requester-avatar'),
      child: SizedBox.square(
        dimension: 58,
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

String _formatDateTime(DateTime value) {
  final local = value.toLocal();
  String two(int number) => number.toString().padLeft(2, '0');
  return '${two(local.day)}/${two(local.month)}/${local.year} ${two(local.hour)}:${two(local.minute)}';
}

String _requesterInitials(String value) {
  final parts = value
      .trim()
      .split(RegExp(r'\s+'))
      .where((part) => part.isNotEmpty);
  final letters = parts.take(2).map((part) => part[0].toUpperCase()).join();
  return letters.isEmpty ? 'CM' : letters;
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

bool _canSubmitCompletion(RescueDetail detail) {
  final status = detail.supportStatus.toLowerCase();
  return status == 'accepted' || status == 'en_route' || status == 'arrived';
}

bool _hasCompletionState(RescueDetail detail) {
  final status = detail.supportStatus.toLowerCase();
  return status == 'pending_review' ||
      status == 'completed' ||
      status == 'rejected';
}
