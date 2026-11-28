import 'dart:io';

import 'package:material_ui/material_ui.dart';
import 'package:image_picker/image_picker.dart';
import 'package:provider/provider.dart';

import '../../../app/routes.dart';
import '../../../app/theme.dart';
import '../../../data/repositories/report_repository.dart';
import '../../../data/repositories/violation_behavior_repository.dart';
import '../../../models/report_model.dart';
import '../../../models/violation_behavior_model.dart';
import '../../../providers/report_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/violation_behavior_provider.dart';

bool _reportOpen = false;
Future<bool> openUserReport(BuildContext context, ReportTarget target) async {
  if (_reportOpen || !target.isValid) return false;
  final session = context.read<SessionProvider>();
  if (!session.hasAuthenticatedSession ||
      !const [
        'Customer',
        'Supporter',
      ].contains(session.currentUser?.userType)) {
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(content: Text('Please sign in to submit a report.')),
    );
    await Navigator.of(context).pushNamed(AppRoutes.login);
    return false;
  }
  _reportOpen = true;
  try {
    return await Navigator.of(context).push<bool>(
          MaterialPageRoute(
            builder: (_) => MultiProvider(
              providers: [
                ChangeNotifierProvider(
                  create: (_) => ReportProvider(
                    context.read<ReportRepository>(),
                    session,
                    target,
                  )..loadAccess(),
                ),
                ChangeNotifierProvider(
                  create: (_) => ViolationBehaviorProvider(
                    context.read<ViolationBehaviorRepository>(),
                  )..load(),
                ),
              ],
              child: const SubmitReportScreen(),
            ),
          ),
        ) ??
        false;
  } finally {
    _reportOpen = false;
  }
}

class ReportEntryButton extends StatelessWidget {
  const ReportEntryButton({
    super.key,
    required this.target,
    required this.label,
  });
  final ReportTarget target;
  final String label;
  @override
  Widget build(BuildContext context) => SizedBox(
    width: double.infinity,
    child: OutlinedButton.icon(
      onPressed: target.isValid ? () => openUserReport(context, target) : null,
      icon: const Icon(Icons.outlined_flag),
      label: Text(label, textAlign: TextAlign.center),
      style: OutlinedButton.styleFrom(
        alignment: Alignment.center,
        padding: const EdgeInsets.symmetric(vertical: 14, horizontal: 16),
      ),
    ),
  );
}

class SubmitReportScreen extends StatefulWidget {
  const SubmitReportScreen({super.key});
  @override
  State<SubmitReportScreen> createState() => _SubmitReportScreenState();
}

class _SubmitReportScreenState extends State<SubmitReportScreen> {
  final _reason = TextEditingController();
  final _picker = ImagePicker();
  String? _behaviorId;
  bool _picking = false;
  late final ReportProvider _report;
  @override
  void initState() {
    super.initState();
    _report = context.read<ReportProvider>();
    _report.addListener(_sessionChanged);
  }

  void _sessionChanged() {
    if (!_report.active) {
      _reason.clear();
      _behaviorId = null;
    }
  }

  @override
  void dispose() {
    _report.removeListener(_sessionChanged);
    _reason.dispose();
    super.dispose();
  }

  Future<void> _pick(ImageSource source) async {
    if (_picking || _report.state == ReportState.submitting) return;
    setState(() => _picking = true);
    try {
      final photo = await _picker.pickImage(source: source);
      if (photo != null && mounted) await _report.choosePhoto(photo.path);
    } on Exception {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text(
              'Unable to open camera or gallery. Check permissions and try again.',
            ),
          ),
        );
      }
    } finally {
      if (mounted) setState(() => _picking = false);
    }
  }

  @override
  Widget build(
    BuildContext context,
  ) => Consumer2<ReportProvider, ViolationBehaviorProvider>(
    builder: (context, report, catalog, _) {
      ViolationBehaviorModel? behavior;
      for (final item in catalog.items) {
        if (item.behaviorId == _behaviorId && item.isActive) behavior = item;
      }
      final maxReason = behavior == null
          ? 1000
          : (1000 - behavior.behaviorName.trim().length - 3).clamp(0, 1000);
      final busy = report.state == ReportState.submitting;
      final access = report.access;
      final serious =
          report.target.type == 'sos' ||
          behavior?.severity.toLowerCase() == 'critical';
      final accessAllowed =
          access == null ||
          access.isAllowed ||
          (access.seriousSafetyReportsAlwaysAccepted && serious);
      final reason = _reason.text.trim();
      final valid =
          report.active &&
          behavior != null &&
          reason.isNotEmpty &&
          reason.length <= maxReason &&
          (!report.target.requiresPhoto || report.photoPath != null) &&
          accessAllowed &&
          !_picking;
      if (report.result != null) {
        return _ReportSubmitted(report: report.result!);
      }
      if (!report.active) {
        return Scaffold(
          appBar: AppBar(title: const Text('Submit a report')),
          body: SafeArea(
            child: Center(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Text(
                  report.error ?? 'Please sign in again to submit a report.',
                ),
              ),
            ),
          ),
        );
      }
      return PopScope(
        canPop: !busy,
        child: Scaffold(
          backgroundColor: AppPalette.ground,
          appBar: AppBar(
            title: const Text('Submit a report'),
            flexibleSpace: const AppHeaderBackground(),
            automaticallyImplyLeading: !busy,
          ),
          body: SafeArea(
            child: ListView(
              padding: const EdgeInsets.all(20),
              children: [
                Text(
                  'COMMUNITY SAFETY',
                  style: Theme.of(context).textTheme.labelLarge?.copyWith(
                    color: AppPalette.primaryDark,
                  ),
                ),
                const SizedBox(height: 10),
                Card(
                  color: AppPalette.primarySoft,
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Row(
                      children: [
                        const Icon(
                          Icons.outlined_flag,
                          color: AppPalette.primaryDark,
                        ),
                        const SizedBox(width: 14),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                'Reporting: ${report.target.label}',
                                style: const TextStyle(
                                  fontWeight: FontWeight.bold,
                                ),
                              ),
                              Text(report.target.name),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: 20),
                const Text(
                  'Violation behavior *',
                  style: TextStyle(fontWeight: FontWeight.bold),
                ),
                const SizedBox(height: 8),
                if (catalog.status == ViolationBehaviorStatus.loading)
                  const LinearProgressIndicator()
                else if (catalog.status == ViolationBehaviorStatus.error) ...[
                  Text(
                    catalog.errorMessage ??
                        'Could not load violation behaviors.',
                  ),
                  TextButton(
                    onPressed: busy ? null : () => catalog.load(),
                    child: const Text('Retry behaviors'),
                  ),
                ] else if (catalog.items.isEmpty) ...[
                  const Text('No active violation behaviors available.'),
                  TextButton(
                    onPressed: busy ? null : () => catalog.load(),
                    child: const Text('Refresh behaviors'),
                  ),
                ] else
                  DropdownButtonFormField<String>(
                    key: ValueKey(behavior?.behaviorId),
                    initialValue: behavior?.behaviorId,
                    isExpanded: true,
                    itemHeight: null,
                    menuMaxHeight: 440,
                    borderRadius: BorderRadius.circular(16),
                    dropdownColor: AppPalette.ground,
                    hint: const Text('Select violation behavior'),
                    selectedItemBuilder: (context) => catalog.items
                        .where((b) => b.isActive && b.behaviorId.isNotEmpty)
                        .map(
                          (b) => Align(
                            alignment: Alignment.centerLeft,
                            child: Text(
                              b.behaviorName,
                              maxLines: 2,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        )
                        .toList(),
                    items: catalog.items
                        .where((b) => b.isActive && b.behaviorId.isNotEmpty)
                        .toList()
                        .asMap()
                        .entries
                        .map(
                          (entry) => DropdownMenuItem(
                            value: entry.value.behaviorId,
                            child: Container(
                              width: double.infinity,
                              constraints: const BoxConstraints(minHeight: 56),
                              padding: const EdgeInsets.symmetric(
                                horizontal: 12,
                                vertical: 14,
                              ),
                              decoration: BoxDecoration(
                                color: entry.key.isOdd
                                    ? Color.alphaBlend(
                                        AppPalette.primaryDark.withValues(
                                          alpha: 0.05,
                                        ),
                                        AppPalette.ground,
                                      )
                                    : AppPalette.ground,
                                border: Border(
                                  bottom: BorderSide(
                                    color: AppPalette.border,
                                    width: 1,
                                  ),
                                ),
                              ),
                              child: Text(
                                entry.value.behaviorName,
                                style: const TextStyle(
                                  fontSize: 14,
                                  height: 1.4,
                                  fontWeight: FontWeight.w500,
                                  color: AppPalette.primaryInk,
                                ),
                              ),
                            ),
                          ),
                        )
                        .toList(),
                    onChanged: busy || !report.active
                        ? null
                        : (id) => setState(() => _behaviorId = id),
                  ),
                if (behavior != null)
                  Padding(
                    padding: const EdgeInsets.only(top: 8),
                    child: Text(behavior.description),
                  ),
                const SizedBox(height: 24),
                const Text(
                  'Reason for reporting *',
                  style: TextStyle(fontWeight: FontWeight.bold),
                ),
                const SizedBox(height: 8),
                TextField(
                  controller: _reason,
                  enabled: !busy && report.active,
                  minLines: 4,
                  maxLines: 7,
                  onChanged: (_) => setState(() {}),
                  decoration: InputDecoration(
                    hintText: 'Describe what happened…',
                    counterText: '${_reason.text.length} / $maxReason',
                    errorText: _reason.text.trim().length > maxReason
                        ? 'Shorten your reason for the selected behavior.'
                        : null,
                  ),
                ),
                if (report.target.supportsPhoto) ...[
                  const SizedBox(height: 24),
                  Text(
                    report.target.requiresPhoto
                        ? 'Report photo *'
                        : 'Report photo (optional)',
                    style: const TextStyle(fontWeight: FontWeight.bold),
                  ),
                  const Text(
                    'Attach one JPEG or PNG photo, up to 5 MB. This is a photo supplied with your report.',
                  ),
                  const SizedBox(height: 10),
                  if (report.photoPath != null) ...[
                    ClipRRect(
                      borderRadius: BorderRadius.circular(14),
                      child: Image.file(
                        File(report.photoPath!),
                        height: 180,
                        fit: BoxFit.contain,
                        errorBuilder: (_, _, _) =>
                            const Text('Photo unavailable. Please replace it.'),
                      ),
                    ),
                    TextButton(
                      onPressed: busy ? null : report.removePhoto,
                      child: const Text('Remove photo'),
                    ),
                  ],
                  Wrap(
                    spacing: 10,
                    children: [
                      OutlinedButton.icon(
                        onPressed: busy || _picking || !report.active
                            ? null
                            : () => _pick(ImageSource.camera),
                        icon: const Icon(Icons.camera_alt_outlined),
                        label: const Text('Take photo'),
                      ),
                      OutlinedButton.icon(
                        onPressed: busy || _picking || !report.active
                            ? null
                            : () => _pick(ImageSource.gallery),
                        icon: const Icon(Icons.photo_outlined),
                        label: Text(
                          report.photoPath == null
                              ? 'Choose photo'
                              : 'Replace photo',
                        ),
                      ),
                    ],
                  ),
                ],
                const SizedBox(height: 20),
                Card(
                  color: AppPalette.primarySoft,
                  child: Padding(
                    padding: const EdgeInsets.all(14),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          access?.message ??
                              report.accessError ??
                              'Checking report submission access…',
                        ),
                        if (access != null && access.limit > 0)
                          Text(
                            'Remaining reports: ${access.remaining} of ${access.limit}',
                          ),
                        if (report.accessError != null)
                          TextButton(
                            onPressed: busy ? null : report.loadAccess,
                            child: const Text('Retry access check'),
                          ),
                      ],
                    ),
                  ),
                ),
                if (report.error != null)
                  Padding(
                    padding: const EdgeInsets.symmetric(vertical: 12),
                    child: Text(
                      report.error!,
                      style: const TextStyle(color: AppPalette.emergency),
                    ),
                  ),
                const SizedBox(height: 16),
                FilledButton.icon(
                  onPressed: valid && !busy
                      ? () async {
                          FocusScope.of(context).unfocus();
                          await report.submit(behavior!, _reason.text);
                        }
                      : null,
                  icon: busy
                      ? const SizedBox(
                          width: 18,
                          height: 18,
                          child: CircularProgressIndicator(strokeWidth: 2),
                        )
                      : const Icon(Icons.send_outlined),
                  label: Text(busy ? 'Submitting…' : 'Submit report'),
                ),
              ],
            ),
          ),
        ),
      );
    },
  );
}

class _ReportSubmitted extends StatelessWidget {
  const _ReportSubmitted({required this.report});
  final SubmittedReport report;
  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: AppPalette.surface,
    body: SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          children: [
            Expanded(
              child: SingleChildScrollView(
                child: Column(
                  children: [
                    const SizedBox(height: 70),
                    const Icon(
                      Icons.check_circle,
                      color: AppPalette.primaryDark,
                      size: 110,
                    ),
                    const SizedBox(height: 24),
                    Text(
                      'Report submitted',
                      style: Theme.of(context).textTheme.headlineMedium
                          ?.copyWith(fontWeight: FontWeight.bold),
                    ),
                    const SizedBox(height: 16),
                    Text(switch (report.status) {
                      'pending' => 'Your report is pending review.',
                      'reviewing' => 'Your report is being reviewed.',
                      'valid' =>
                        'Your report has been reviewed and marked valid.',
                      'invalid' =>
                        'Your report has been reviewed and marked invalid.',
                      _ => 'Your report was received.',
                    }, textAlign: TextAlign.center),
                    const SizedBox(height: 26),
                    const Text(
                      'The moderation team will review your report and take appropriate action according to community guidelines.',
                      textAlign: TextAlign.center,
                    ),
                  ],
                ),
              ),
            ),
            SizedBox(
              width: double.infinity,
              child: FilledButton(
                onPressed: () => Navigator.of(context).pop(true),
                child: const Text('Done'),
              ),
            ),
          ],
        ),
      ),
    ),
  );
}
