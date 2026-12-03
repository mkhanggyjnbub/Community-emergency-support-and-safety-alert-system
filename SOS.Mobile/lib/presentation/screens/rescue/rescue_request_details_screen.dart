import '../../../models/report_model.dart';
import '../../../providers/session_provider.dart';
import '../report/submit_report_screen.dart';

import 'dart:async';
import 'dart:io';

import '../../../models/app_failure.dart';

import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../models/location_model.dart';
import '../../../models/rescue_model.dart';
import '../../../providers/rescue_provider.dart';
import '../../../services/rescue_completion_photo_service.dart';

import 'package:provider/provider.dart';
import 'package:url_launcher/url_launcher.dart';

class RescueRequestDetailsScreen extends StatefulWidget {
  const RescueRequestDetailsScreen({
    super.key,
    required this.detail,
    this.completionPhotoService,
  });

  final RescueDetail? detail;
  final RescueCompletionPhotoService? completionPhotoService;

  @override
  State<RescueRequestDetailsScreen> createState() =>
      _RescueRequestDetailsScreenState();
}

class _RescueRequestDetailsScreenState
    extends State<RescueRequestDetailsScreen> {
  bool _requestingAdditionalSupport = false;
  bool _submittingCompletion = false;
  bool _capturingCompletionPhoto = false;
  bool _completionNeedsStatusCheck = false;
  bool _completionSubmitted = false;
  bool _cancelling = false;
  bool _refreshingRealtimeDetail = false;
  late final RescueCompletionPhotoService _completionPhoto;
  late RescueDetail? _detail;
  RescueProvider? _rescueProvider;
  int _seenRealtimeRevision = 0;

  @override
  void initState() {
    super.initState();
    _detail = widget.detail;
    _completionPhoto =
        widget.completionPhotoService ?? RescueCompletionPhotoService();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final provider = context.read<RescueProvider>();
    if (identical(provider, _rescueProvider)) return;
    _rescueProvider?.removeListener(_handleRealtimeChange);
    _rescueProvider = provider;
    _seenRealtimeRevision = provider.realtimeRevision;
    provider.addListener(_handleRealtimeChange);
  }

  @override
  void didUpdateWidget(covariant RescueRequestDetailsScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.detail?.rescueRequestId != widget.detail?.rescueRequestId) {
      _detail = widget.detail;
    }
  }

  @override
  void dispose() {
    _rescueProvider?.removeListener(_handleRealtimeChange);
    super.dispose();
  }

  void _handleRealtimeChange() {
    final provider = _rescueProvider;
    final detail = _detail;
    if (provider == null || detail == null) return;
    if (_seenRealtimeRevision == provider.realtimeRevision) return;
    _seenRealtimeRevision = provider.realtimeRevision;
    final sosMatches =
        provider.lastRealtimeSosRequestId == null ||
        provider.lastRealtimeSosRequestId == detail.sosRequestId;
    final rescueMatches =
        provider.lastRealtimeRescueRequestId == null ||
        provider.lastRealtimeRescueRequestId == detail.rescueRequestId;
    if (sosMatches && rescueMatches) unawaited(_reloadRealtimeDetail());
  }

  Future<void> _reloadRealtimeDetail() async {
    final provider = _rescueProvider;
    final current = _detail;
    if (provider == null || current == null || _refreshingRealtimeDetail) {
      return;
    }
    _refreshingRealtimeDetail = true;
    try {
      final refreshed = await provider.getDetail(current.rescueRequestId);
      if (!mounted || _detail?.rescueRequestId != refreshed.rescueRequestId) {
        return;
      }
      setState(() => _detail = refreshed);
    } catch (_) {
      // Keep the last known detail; the next event or navigation retries.
    } finally {
      _refreshingRealtimeDetail = false;
    }
  }

  @override
  Widget build(BuildContext context) {
    final rescue = _detail;
    return Scaffold(
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('SOS request detail'),
      ),
      body: rescue == null
          ? const _UnavailableDetail()
          : ListView(
              padding: const EdgeInsets.fromLTRB(20, 20, 20, 32),
              children: [
                _SituationHeader(detail: rescue),
                const SizedBox(height: 16),
                if (rescue.supportStatus != 'cancelled')
                  FilledButton.icon(
                    key: const ValueKey('open-rescue-detail-map'),
                    onPressed: () => _openDirections(rescue),
                    icon: const Icon(Icons.directions_outlined),
                    label: const Text('Get directions to SOS location'),
                    style: FilledButton.styleFrom(
                      minimumSize: const Size.fromHeight(52),
                    ),
                  ),
                if (context.watch<SessionProvider>().currentUser?.userType ==
                        'Supporter' &&
                    const [
                      'accepted',
                      'en_route',
                      'arrived',
                      'completed',
                    ].contains(rescue.supportStatus) &&
                    (rescue.sosStatus == 'resolved' ||
                        !rescue.triggeredAt
                            .toUtc()
                            .add(const Duration(minutes: 15))
                            .isAfter(DateTime.now().toUtc())))
                  ReportEntryButton(
                    target: ReportTarget(
                      type: 'sos',
                      id: rescue.sosRequestId,
                      name: rescue.message,
                    ),
                    label: 'Report this SOS',
                  ),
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
                if (_hasCompletionState(rescue) ||
                    _completionSubmitted ||
                    _canRequestAdditionalSupport(rescue)) ...[
                  Text(
                    'Mission actions',
                    style: Theme.of(context).textTheme.titleLarge?.copyWith(
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  const SizedBox(height: 12),
                ],
                if (_hasCompletionState(rescue) || _completionSubmitted) ...[
                  _CompletionStateCard(
                    status: _completionSubmitted
                        ? 'reserved'
                        : rescue.supportStatus,
                    note: rescue.reviewNote,
                  ),
                  const SizedBox(height: 12),
                ],
                if (_canSubmitCompletion(rescue) && !_completionSubmitted) ...[
                  FilledButton.icon(
                    key: const ValueKey('submit-rescue-completion'),
                    onPressed:
                        _submittingCompletion || _capturingCompletionPhoto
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
                          ? 'Uploading photo…'
                          : 'Submit completion photo',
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
                          : 'Request more supporters',
                    ),
                    style: OutlinedButton.styleFrom(
                      minimumSize: const Size.fromHeight(48),
                    ),
                  ),
                  const SizedBox(height: 12),
                ],
                if (_canCancelRescue(rescue)) ...[
                  OutlinedButton.icon(
                    key: const ValueKey('cancel-accepted-rescue'),
                    onPressed: _cancelling
                        ? null
                        : () => _cancelAcceptedRescue(rescue),
                    icon: _cancelling
                        ? const SizedBox.square(
                            dimension: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.cancel_outlined),
                    label: Text(
                      _cancelling
                          ? 'Cancelling response...'
                          : 'Cancel accepted rescue',
                    ),
                    style: OutlinedButton.styleFrom(
                      minimumSize: const Size.fromHeight(48),
                      foregroundColor: Theme.of(context).colorScheme.error,
                      side: BorderSide(
                        color: Theme.of(context).colorScheme.error,
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),
                ],
              ],
            ),
    );
  }

  Future<void> _openDirections(RescueDetail rescue) async {
    await Navigator.pushNamed(
      context,
      AppRoutes.map,
      arguments: LocationDetail(
        sosRequestId: rescue.sosRequestId,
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
    final input = await showModalBottomSheet<_AdditionalSupportInput>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (context) => const _AdditionalSupportSheet(),
    );
    if (input == null || !mounted) return;

    setState(() => _requestingAdditionalSupport = true);
    try {
      final result = await context
          .read<RescueProvider>()
          .createAdditionalRequest(
            rescue.rescueRequestId,
            input.reason,
            input.requestedSupporterCount,
          );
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
    if (_capturingCompletionPhoto || _submittingCompletion) return;
    setState(() => _capturingCompletionPhoto = true);
    try {
      if (_completionNeedsStatusCheck &&
          !await _checkCompletionStatus(rescue)) {
        return;
      }
      while (mounted) {
        final imagePath = await _captureCompletionPhoto();
        if (imagePath == null || !mounted) return;
        final file = File(imagePath);
        final confirmed = await showDialog<bool>(
          context: context,
          builder: (dialogContext) => Image.file(
            file,
            cacheWidth: 720,
            fit: BoxFit.cover,
            frameBuilder: (_, child, frame, _) => _completionPhotoDialog(
              dialogContext,
              preview: frame == null
                  ? const Center(child: CircularProgressIndicator())
                  : child,
              canSubmit: frame != null,
            ),
            errorBuilder: (_, _, _) => _completionPhotoDialog(
              dialogContext,
              preview: const Center(
                child: Text('Could not read the photo. Please retake it.'),
              ),
              canSubmit: false,
            ),
          ),
        );
        if (!mounted || confirmed == null) return;
        if (!confirmed) continue;
        if (_detail?.rescueRequestId == rescue.rescueRequestId &&
            _canSubmitCompletion(_detail!)) {
          await _uploadCompletionPhoto(rescue, imagePath);
        }
        return;
      }
    } finally {
      if (mounted) setState(() => _capturingCompletionPhoto = false);
    }
  }

  Future<String?> _captureCompletionPhoto() async {
    try {
      return await _completionPhoto.capture();
    } on PlatformException catch (error) {
      if (!mounted) return null;
      final permissionDenied = const {
        'camera_access_denied',
        'camera_access_denied_without_prompt',
        'camera_access_restricted',
      }.contains(error.code);
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            permissionDenied
                ? 'Camera access is required to submit rescue completion evidence. Enable Camera permission in app settings and try again.'
                : 'Unable to open the camera. Check that this device has an available camera and try again.',
          ),
        ),
      );
    } catch (_) {
      if (!mounted) return null;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Unable to take a photo. Please try again.'),
        ),
      );
    }
    return null;
  }

  Widget _completionPhotoDialog(
    BuildContext context, {
    required Widget preview,
    required bool canSubmit,
  }) => AlertDialog(
    title: const Text('Confirm support completion'),
    scrollable: true,
    content: Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        ClipRRect(
          borderRadius: BorderRadius.circular(12),
          child: SizedBox(height: 220, width: double.infinity, child: preview),
        ),
        const SizedBox(height: 12),
        const Text(
          'The Customer will have 5 minutes to confirm the result. You remain reserved for this SOS until it is confirmed or automatically closed.',
        ),
      ],
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      TextButton(
        onPressed: () => Navigator.pop(context, false),
        child: const Text('Retake'),
      ),
      FilledButton(
        onPressed: canSubmit ? () => Navigator.pop(context, true) : null,
        child: const Text('Submit'),
      ),
    ],
  );

  Future<void> _uploadCompletionPhoto(
    RescueDetail rescue,
    String imagePath,
  ) async {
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
            'Completion submitted. Waiting up to 5 minutes for Customer confirmation.',
          ),
        ),
      );
    } catch (error) {
      if (!mounted) return;
      if (error is AppFailure &&
          (error.kind == FailureKind.network ||
              error.kind == FailureKind.server)) {
        _completionNeedsStatusCheck = true;
        if (!await _checkCompletionStatus(rescue) || !mounted) return;
      }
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

  Future<bool> _checkCompletionStatus(RescueDetail rescue) async {
    try {
      final refreshed = await context.read<RescueProvider>().getDetail(
        rescue.rescueRequestId,
      );
      if (!mounted || _detail?.rescueRequestId != refreshed.rescueRequestId) {
        return false;
      }
      setState(() => _detail = refreshed);
      _completionNeedsStatusCheck = false;
      if (_hasCompletionState(refreshed)) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Completion has already been submitted.'),
          ),
        );
        return false;
      }
      return _canSubmitCompletion(refreshed);
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text(
              'Could not verify submission. Try again to check its status.',
            ),
          ),
        );
      }
      return false;
    }
  }

  Future<void> _cancelAcceptedRescue(RescueDetail rescue) async {
    final reason = await showDialog<String>(
      context: context,
      builder: (_) => const _RescueCancellationDialog(),
    );
    if (reason == null || !mounted) return;

    setState(() => _cancelling = true);
    try {
      await context.read<RescueProvider>().cancel(
        rescue.rescueRequestId,
        reason,
      );
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Your response was cancelled. The Customer was notified and the system is finding another Supporter.',
          ),
        ),
      );
      Navigator.of(context).pop(true);
    } catch (_) {
      if (!mounted) return;
      final provider = context.read<RescueProvider>();
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            provider.cancellationError ??
                'Unable to cancel this rescue response.',
          ),
        ),
      );
    } finally {
      if (mounted) setState(() => _cancelling = false);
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

class _RescueCancellationDialog extends StatefulWidget {
  const _RescueCancellationDialog();

  @override
  State<_RescueCancellationDialog> createState() =>
      _RescueCancellationDialogState();
}

class _RescueCancellationDialogState extends State<_RescueCancellationDialog> {
  final _formKey = GlobalKey<FormState>();
  final _reasonController = TextEditingController();

  @override
  void dispose() {
    _reasonController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: const Text('Cancel accepted rescue?'),
      content: SingleChildScrollView(
        child: Form(
          key: _formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text(
                'Tell the Customer why you cannot continue. The system will immediately look for another Supporter.',
              ),
              const SizedBox(height: 16),
              TextFormField(
                key: const ValueKey('rescue-cancel-reason'),
                controller: _reasonController,
                maxLength: 500,
                minLines: 3,
                maxLines: 5,
                autofocus: true,
                decoration: const InputDecoration(
                  labelText: 'Reason for cancelling',
                  hintText: 'For example: an urgent personal issue came up',
                  alignLabelWithHint: true,
                ),
                validator: (value) => value == null || value.trim().isEmpty
                    ? 'Enter a reason before cancelling.'
                    : null,
              ),
            ],
          ),
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Keep rescue'),
        ),
        FilledButton(
          key: const ValueKey('confirm-rescue-cancellation'),
          onPressed: () {
            if (_formKey.currentState?.validate() != true) return;
            Navigator.pop(context, _reasonController.text.trim());
          },
          style: FilledButton.styleFrom(
            backgroundColor: Theme.of(context).colorScheme.error,
          ),
          child: const Text('Cancel rescue'),
        ),
      ],
    );
  }
}

class _AdditionalSupportInput {
  const _AdditionalSupportInput(this.reason, this.requestedSupporterCount);

  final String reason;
  final int requestedSupporterCount;
}

class _AdditionalSupportSheet extends StatefulWidget {
  const _AdditionalSupportSheet();

  @override
  State<_AdditionalSupportSheet> createState() =>
      _AdditionalSupportSheetState();
}

class _AdditionalSupportSheetState extends State<_AdditionalSupportSheet> {
  final _formKey = GlobalKey<FormState>();
  final _reasonController = TextEditingController();
  final _countController = TextEditingController(text: '1');

  @override
  void dispose() {
    _reasonController.dispose();
    _countController.dispose();
    super.dispose();
  }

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
              'Request reinforcement',
              style: Theme.of(
                context,
              ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 8),
            Text(
              'Nearby eligible Supporters will be invited automatically. A Dispatcher will be notified, but each Supporter must accept before being assigned.',
              style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                color: Theme.of(context).colorScheme.onSurfaceVariant,
                height: 1.45,
              ),
            ),
            const SizedBox(height: 20),
            Form(
              key: _formKey,
              child: Column(
                children: [
                  TextFormField(
                    key: const ValueKey('additional-support-reason'),
                    controller: _reasonController,
                    maxLength: 500,
                    minLines: 3,
                    maxLines: 5,
                    decoration: const InputDecoration(
                      labelText: 'Why is reinforcement needed?',
                      hintText: 'For example: moving an injured person safely',
                      alignLabelWithHint: true,
                    ),
                    validator: (value) => value == null || value.trim().isEmpty
                        ? 'Enter a reason for the reinforcement request.'
                        : null,
                  ),
                  const SizedBox(height: 12),
                  TextFormField(
                    key: const ValueKey('additional-support-count'),
                    controller: _countController,
                    keyboardType: TextInputType.number,
                    inputFormatters: [FilteringTextInputFormatter.digitsOnly],
                    decoration: const InputDecoration(
                      labelText: 'Number of additional Supporters',
                      helperText: 'Enter 1 or 2',
                    ),
                    validator: (value) {
                      final count = int.tryParse(value?.trim() ?? '');
                      return count == null || count < 1 || count > 2
                          ? 'Enter a number from 1 to 2.'
                          : null;
                    },
                  ),
                ],
              ),
            ),
            const SizedBox(height: 20),
            FilledButton(
              key: const ValueKey('submit-additional-support-request'),
              onPressed: () {
                if (_formKey.currentState?.validate() != true) return;
                Navigator.pop(
                  context,
                  _AdditionalSupportInput(
                    _reasonController.text.trim(),
                    int.parse(_countController.text.trim()),
                  ),
                );
              },
              style: FilledButton.styleFrom(
                minimumSize: const Size.fromHeight(48),
              ),
              child: const Text('Send reinforcement request'),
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
        'Rescue completed',
        'The Customer confirmed the result or the confirmation window ended.',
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
        'Waiting for Customer confirmation',
        'You are reserved for this SOS and cannot accept another request during the 5-minute confirmation window.',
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
  final sosStatus = detail.sosStatus.toLowerCase();
  return detail.additionalRescueRequestId == null &&
      (sosStatus == 'pending' || sosStatus == 'active') &&
      (status == 'accepted' || status == 'en_route' || status == 'arrived');
}

bool _canCancelRescue(RescueDetail detail) =>
    _canRequestAdditionalSupport(detail);

bool _hasCompletionState(RescueDetail detail) {
  final status = detail.supportStatus.toLowerCase();
  return status == 'reserved' ||
      status == 'pending_review' ||
      status == 'completed' ||
      status == 'rejected';
}
