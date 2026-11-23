import 'dart:io';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../app/routes.dart';
import '../../../models/app_failure.dart';
import '../../../models/evidence_model.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/evidence_provider.dart';
import '../../../providers/session_provider.dart';
import '../../components/app_page_chrome.dart';
import '../../components/notification_bell.dart';
import 'evidence_detail_screen.dart';
import 'evidence_form_screen.dart';
import 'evidence_theme.dart';
import 'protected_evidence_image.dart';

class EvidenceManagementScreen extends StatefulWidget {
  const EvidenceManagementScreen({super.key});

  @override
  State<EvidenceManagementScreen> createState() =>
      _EvidenceManagementScreenState();
}

class _EvidenceManagementScreenState extends State<EvidenceManagementScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      if (!mounted) return;
      final user = context.read<SessionProvider>().currentUser;
      if (user == null) return;
      try {
        if (context.read<ConnectivityProvider>().isOnline) {
          await context.read<EvidenceProvider>().loadList(user.id);
        } else {
          await context.read<EvidenceProvider>().loadOfflinePreview(user.id);
        }
      } on AppFailure {
        // The provider exposes the failure state and the screen renders retry.
      }
    });
  }

  Future<void> _reload() async {
    await context.read<EvidenceProvider>().reload();
  }

  Future<void> _create() async {
    final wasOnline = context.read<ConnectivityProvider>().isOnline;
    if (!wasOnline) {
      final user = context.read<SessionProvider>().currentUser;
      if (user == null) return;
      await context.read<EvidenceProvider>().loadOfflinePreview(user.id);
      if (!mounted) return;
    }
    final created = await Navigator.of(context).push<EvidenceModel>(
      MaterialPageRoute(builder: (_) => const EvidenceFormScreen()),
    );
    if (created == null || !mounted) return;

    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        behavior: SnackBarBehavior.floating,
        content: Row(
          children: [
            Icon(
              wasOnline ? Icons.cloud_upload_outlined : Icons.offline_pin,
              color: Colors.white,
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                wasOnline
                    ? 'Saved locally. Uploading in the background.'
                    : 'Saved offline. It will upload after you reconnect and unlock Evidence.',
              ),
            ),
          ],
        ),
      ),
    );
  }

  Future<void> _open(EvidenceModel evidence) async {
    if (!await _requestPin()) return;
    await WidgetsBinding.instance.endOfFrame;
    if (!mounted) return;
    final changed = await Navigator.of(context).push<bool>(
      MaterialPageRoute(
        builder: (_) =>
            EvidenceDetailScreen(evidenceGroupId: evidence.evidenceGroupId),
      ),
    );
    if (changed == true && mounted) _reload();
  }

  Future<bool> _requestPin() async {
    final user = context.read<SessionProvider>().currentUser;
    if (user == null) return false;
    final provider = context.read<EvidenceProvider>();
    final result = await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _EvidencePinSheet(
        onVerify: (pin) => provider.unlockForDetail(user.id, pin),
      ),
    );
    return result ?? false;
  }

  @override
  Widget build(
    BuildContext context,
  ) => Consumer2<EvidenceProvider, ConnectivityProvider>(
    builder: (context, evidence, connectivity, _) => Theme(
      data: evidenceTheme(context),
      child: Scaffold(
        backgroundColor: AppPalette.ground,
        appBar: AppBar(
          flexibleSpace: const AppHeaderBackground(),
          title: const Text('Evidence Management'),
          actions: [
            IconButton(
              tooltip: 'Evidence access requests',
              onPressed: () =>
                  Navigator.pushNamed(context, AppRoutes.evidenceAccess),
              icon: const Icon(Icons.admin_panel_settings_outlined),
            ),
            const NotificationBell(),
            Padding(
              padding: const EdgeInsets.only(right: 12),
              child: IconButton.filled(
                tooltip: connectivity.isOnline
                    ? 'Create Evidence'
                    : 'Create Evidence offline',
                onPressed: _create,
                style: IconButton.styleFrom(
                  backgroundColor: AppPalette.primaryDark,
                  foregroundColor: Colors.white,
                ),
                icon: const Icon(Icons.add_rounded),
              ),
            ),
          ],
        ),
        body: Column(
          children: [
            const Padding(
              padding: EdgeInsets.fromLTRB(16, 14, 16, 4),
              child: AppPageIntro(
                icon: Icons.photo_library_rounded,
                title: 'Evidence vault',
                subtitle:
                    'Secure storage for incident photos, videos and audio evidence.',
              ),
            ),
            Expanded(
              child: !connectivity.isOnline
                  ? _buildOfflineList(evidence)
                  : _buildEvidenceList(evidence),
            ),
          ],
        ),
      ),
    ),
  );

  Widget _buildOfflineList(EvidenceProvider provider) => Column(
    children: [
      Container(
        width: double.infinity,
        margin: const EdgeInsets.all(16),
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          color: const Color(0xFFE5E7EB),
          borderRadius: BorderRadius.circular(14),
        ),
        child: const Row(
          children: [
            Icon(Icons.cloud_off_outlined, color: Color(0xFF64748B)),
            SizedBox(width: 10),
            Expanded(
              child: Text(
                'Offline mode: you can create new evidence. Existing evidence remains locked until you reconnect.',
                style: TextStyle(color: Color(0xFF475569)),
              ),
            ),
          ],
        ),
      ),
      Expanded(
        child: provider.items.isEmpty
            ? const Center(child: Text('No cached Evidence information.'))
            : ListView.separated(
                padding: const EdgeInsets.fromLTRB(16, 0, 16, 96),
                itemCount: provider.items.length,
                separatorBuilder: (_, _) => const SizedBox(height: 10),
                itemBuilder: (_, index) => _EvidenceCard(
                  evidence: provider.items[index],
                  enabled: false,
                  offline: true,
                  onTap: () {},
                ),
              ),
      ),
    ],
  );

  Widget _buildEvidenceList(EvidenceProvider provider) {
    final items = provider.items;
    if (provider.listState == EvidenceLoadState.loading && items.isEmpty) {
      return const Center(child: CircularProgressIndicator());
    }
    if (items.isEmpty) {
      return const Center(
        child: Padding(
          padding: EdgeInsets.all(32),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(
                Icons.add_photo_alternate_outlined,
                size: 68,
                color: AppPalette.textMuted,
              ),
              SizedBox(height: 14),
              Text(
                'No evidence saved yet',
                style: TextStyle(fontWeight: FontWeight.w800, fontSize: 18),
              ),
              SizedBox(height: 7),
              Text(
                'Use the + button to add a photo, take a photo, or record audio.',
                textAlign: TextAlign.center,
                style: TextStyle(color: Color(0xFF64748B), height: 1.4),
              ),
            ],
          ),
        ),
      );
    }
    return RefreshIndicator(
      onRefresh: _reload,
      child: ListView.separated(
        padding: const EdgeInsets.fromLTRB(16, 12, 16, 96),
        itemCount: items.length,
        separatorBuilder: (_, _) => const SizedBox(height: 10),
        itemBuilder: (context, index) => _EvidenceCard(
          evidence: items[index],
          enabled: true,
          offline: false,
          onTap: () => _open(items[index]),
        ),
      ),
    );
  }
}

class _EvidencePinSheet extends StatefulWidget {
  const _EvidencePinSheet({required this.onVerify});

  final Future<void> Function(String pin) onVerify;

  @override
  State<_EvidencePinSheet> createState() => _EvidencePinSheetState();
}

class _EvidencePinSheetState extends State<_EvidencePinSheet> {
  String _pin = '';
  bool _hidden = true;
  bool _checking = false;
  String? _error;

  void _enterDigit(String digit) {
    if (_checking || _pin.length >= 6) return;
    setState(() {
      _pin += digit;
      _error = null;
    });
  }

  void _backspace() {
    if (_checking || _pin.isEmpty) return;
    setState(() {
      _pin = _pin.substring(0, _pin.length - 1);
      _error = null;
    });
  }

  Future<void> _verify() async {
    final pin = _pin;
    if (!RegExp(r'^\d{6}$').hasMatch(pin)) {
      setState(() => _error = 'Enter your 6-digit PIN.');
      return;
    }
    if (_checking) return;
    setState(() {
      _checking = true;
      _error = null;
    });
    try {
      await widget.onVerify(pin);
    } on AppFailure catch (failure) {
      if (!mounted) return;
      setState(() {
        _checking = false;
        _error = failure.message;
      });
      return;
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _checking = false;
        _error = 'Unable to verify this PIN.';
      });
      return;
    }
    if (!mounted) return;
    Navigator.of(context).pop(true);
  }

  @override
  Widget build(BuildContext context) => Padding(
    padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
    child: Container(
      padding: const EdgeInsets.fromLTRB(24, 12, 24, 28),
      decoration: const BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.vertical(top: Radius.circular(28)),
      ),
      child: SafeArea(
        top: false,
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 42,
                height: 4,
                decoration: BoxDecoration(
                  color: const Color(0xFFD5DEDB),
                  borderRadius: BorderRadius.circular(10),
                ),
              ),
              const SizedBox(height: 22),
              Container(
                width: 58,
                height: 58,
                decoration: const BoxDecoration(
                  color: Color(0xFFD9FAED),
                  shape: BoxShape.circle,
                ),
                child: const Icon(
                  Icons.lock_outline_rounded,
                  color: AppPalette.primaryDark,
                  size: 28,
                ),
              ),
              const SizedBox(height: 14),
              const Text(
                'Unlock evidence details',
                style: TextStyle(fontSize: 20, fontWeight: FontWeight.w800),
              ),
              const SizedBox(height: 6),
              const Text(
                'Enter your 6-digit PIN to view the files and details.',
                textAlign: TextAlign.center,
                style: TextStyle(color: Color(0xFF64748B)),
              ),
              const SizedBox(height: 18),
              Row(
                children: [
                  const Text(
                    'Evidence PIN',
                    style: TextStyle(fontWeight: FontWeight.w700),
                  ),
                  const Spacer(),
                  IconButton(
                    tooltip: _hidden ? 'Show PIN' : 'Hide PIN',
                    onPressed: _checking
                        ? null
                        : () => setState(() => _hidden = !_hidden),
                    icon: Icon(
                      _hidden
                          ? Icons.visibility_outlined
                          : Icons.visibility_off_outlined,
                    ),
                  ),
                ],
              ),
              Row(
                children: List.generate(
                  6,
                  (index) => Expanded(
                    child: AnimatedContainer(
                      duration: const Duration(milliseconds: 160),
                      height: 50,
                      margin: EdgeInsets.only(
                        left: index == 0 ? 0 : 3,
                        right: index == 5 ? 0 : 3,
                      ),
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: index < _pin.length
                            ? const Color(0xFFE7F8F2)
                            : const Color(0xFFF7FAF9),
                        borderRadius: BorderRadius.circular(12),
                        border: Border.all(
                          color: index == _pin.length
                              ? AppPalette.primaryDark
                              : const Color(0xFFD8E4E0),
                          width: index == _pin.length ? 1.6 : 1,
                        ),
                      ),
                      child: Text(
                        index < _pin.length
                            ? (_hidden ? '●' : _pin[index])
                            : '',
                        style: const TextStyle(
                          fontSize: 20,
                          fontWeight: FontWeight.w800,
                        ),
                      ),
                    ),
                  ),
                ),
              ),
              AnimatedSize(
                duration: const Duration(milliseconds: 160),
                child: _error == null
                    ? const SizedBox(height: 12)
                    : Padding(
                        padding: const EdgeInsets.only(top: 8),
                        child: Text(
                          _error!,
                          textAlign: TextAlign.center,
                          style: const TextStyle(
                            color: Color(0xFFC62828),
                            fontSize: 12,
                          ),
                        ),
                      ),
              ),
              const SizedBox(height: 8),
              GridView.count(
                crossAxisCount: 3,
                shrinkWrap: true,
                physics: const NeverScrollableScrollPhysics(),
                mainAxisSpacing: 8,
                crossAxisSpacing: 10,
                childAspectRatio: 1.75,
                children: [
                  for (final digit in const [
                    '1',
                    '2',
                    '3',
                    '4',
                    '5',
                    '6',
                    '7',
                    '8',
                    '9',
                  ])
                    _PinKey(
                      label: digit,
                      onTap: _checking ? null : () => _enterDigit(digit),
                    ),
                  const SizedBox.shrink(),
                  _PinKey(
                    label: '0',
                    onTap: _checking ? null : () => _enterDigit('0'),
                  ),
                  _PinKey(
                    icon: Icons.backspace_outlined,
                    onTap: _checking || _pin.isEmpty ? null : _backspace,
                  ),
                ],
              ),
              const SizedBox(height: 16),
              SizedBox(
                width: double.infinity,
                height: 52,
                child: FilledButton.icon(
                  onPressed: _checking ? null : _verify,
                  style: FilledButton.styleFrom(
                    backgroundColor: AppPalette.primaryDark,
                    foregroundColor: Colors.white,
                    disabledBackgroundColor: const Color(0xFF9BDDC8),
                    disabledForegroundColor: Colors.white,
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(16),
                    ),
                  ),
                  icon: _checking
                      ? const SizedBox.square(
                          dimension: 18,
                          child: CircularProgressIndicator(strokeWidth: 2),
                        )
                      : const Icon(Icons.lock_open_rounded),
                  label: Text(_checking ? 'Verifying...' : 'View details'),
                ),
              ),
            ],
          ),
        ),
      ),
    ),
  );
}

class _PinKey extends StatelessWidget {
  const _PinKey({this.label, this.icon, required this.onTap});

  final String? label;
  final IconData? icon;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Material(
    color: onTap == null ? const Color(0xFFF1F5F3) : const Color(0xFFF7FAF9),
    borderRadius: BorderRadius.circular(14),
    child: InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(14),
      child: Container(
        alignment: Alignment.center,
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(14),
          border: Border.all(color: const Color(0xFFD8E4E0)),
        ),
        child: icon != null
            ? Icon(icon, color: const Color(0xFF52645F))
            : Text(
                label!,
                style: const TextStyle(
                  color: Color(0xFF17211E),
                  fontSize: 20,
                  fontWeight: FontWeight.w700,
                ),
              ),
      ),
    ),
  );
}

class _EvidenceCard extends StatelessWidget {
  const _EvidenceCard({
    required this.evidence,
    required this.enabled,
    required this.offline,
    required this.onTap,
  });

  final EvidenceModel evidence;
  final bool enabled;
  final bool offline;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Opacity(
    opacity: enabled ? 1 : 0.55,
    child: Card(
      elevation: 0,
      color: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: const BorderSide(color: Color(0xFFE2ECE8)),
      ),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: enabled ? onTap : null,
        child: Row(
          children: [
            SizedBox(width: 112, height: 104, child: _preview(context)),
            Expanded(
              child: Padding(
                padding: const EdgeInsets.all(14),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      evidence.evidenceTitle,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(fontWeight: FontWeight.w800),
                    ),
                    const SizedBox(height: 8),
                    Text(
                      '${evidence.mediaSummary} · ${evidence.sourceType == 'SOS' ? 'From SOS' : 'Manual'}',
                      style: const TextStyle(
                        color: Color(0xFF64748B),
                        fontSize: 12,
                      ),
                    ),
                    if (evidence.isPending) ...[
                      const SizedBox(height: 6),
                      Text(
                        _syncMessage(evidence),
                        maxLines: 2,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(
                          color: Color(0xFFF59E0B),
                          fontSize: 12,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ],
                  ],
                ),
              ),
            ),
            const Padding(
              padding: EdgeInsets.only(right: 10),
              child: Icon(Icons.chevron_right),
            ),
          ],
        ),
      ),
    ),
  );

  String _syncMessage(EvidenceModel evidence) {
    if (evidence.syncStatus == 'UPLOADING') {
      return 'Uploading to server...';
    }
    if (evidence.syncStatus == 'FAILED') {
      final error = evidence.lastSyncError?.trim();
      return error == null || error.isEmpty
          ? 'Upload stopped. Delete this local Evidence and create it again.'
          : 'Upload stopped: $error';
    }
    return 'Waiting for background sync...';
  }

  Widget _placeholder() => Container(
    color: const Color(0xFFE7F5F0),
    child: Icon(
      _iconFor(evidence.mediaType),
      size: 42,
      color: AppPalette.primaryDark,
    ),
  );

  Widget _preview(BuildContext context) {
    final image = evidence.imageAttachments.firstOrNull;
    if (offline || image == null) {
      return _placeholder();
    }
    final localPath = image.localFilePath;
    if (localPath != null && localPath.isNotEmpty) {
      return Image.file(
        File(localPath),
        fit: BoxFit.cover,
        errorBuilder: (_, _, _) => _placeholder(),
      );
    }
    if (image.fileUrl.startsWith('http') &&
        context.read<EvidenceProvider>().isUnlocked) {
      return ProtectedEvidenceImage(
        url: image.fileUrl,
        fit: BoxFit.cover,
        errorBuilder: (_) => _placeholder(),
      );
    }
    return _placeholder();
  }
}

IconData _iconFor(String mediaType) => switch (mediaType.toLowerCase()) {
  'video' => Icons.videocam_outlined,
  'audio' => Icons.mic_none_outlined,
  'document' => Icons.description_outlined,
  _ => Icons.image_outlined,
};
