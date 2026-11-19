import 'dart:async';
import 'dart:io';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/evidence_model.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/evidence_media_provider.dart';
import '../../../providers/evidence_provider.dart';
import 'evidence_form_screen.dart';
import 'evidence_theme.dart';
import 'protected_evidence_image.dart';

class EvidenceDetailScreen extends StatelessWidget {
  const EvidenceDetailScreen({super.key, required this.evidenceGroupId});

  final String evidenceGroupId;

  @override
  Widget build(BuildContext context) => ChangeNotifierProvider(
    create: (_) => EvidenceMediaProvider.device(),
    child: _EvidenceDetailView(evidenceGroupId: evidenceGroupId),
  );
}

class _EvidenceDetailView extends StatefulWidget {
  const _EvidenceDetailView({required this.evidenceGroupId});

  final String evidenceGroupId;

  @override
  State<_EvidenceDetailView> createState() => _EvidenceDetailScreenState();
}

class _EvidenceDetailScreenState extends State<_EvidenceDetailView> {
  late Future<EvidenceDetailModel> _detail;
  EvidenceMediaProvider? _media;
  bool _deleting = false;

  @override
  void initState() {
    super.initState();
    _reload();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _media ??= context.read<EvidenceMediaProvider>();
  }

  @override
  void dispose() {
    if (_media case final media?) unawaited(media.stopPlayback());
    super.dispose();
  }

  void _reload() {
    _detail = context.read<EvidenceProvider>().getDetail(
      widget.evidenceGroupId,
    );
  }

  Future<void> _edit(EvidenceModel evidence) async {
    final updated = await Navigator.of(context).push<EvidenceModel>(
      MaterialPageRoute(builder: (_) => EvidenceFormScreen(initial: evidence)),
    );
    if (updated != null && mounted) setState(_reload);
  }

  Future<void> _delete(EvidenceModel evidence) async {
    if (_deleting) return;
    final provider = context.read<EvidenceProvider>();
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => Dialog(
        backgroundColor: Colors.white,
        insetPadding: const EdgeInsets.symmetric(horizontal: 28),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(28)),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(24, 26, 24, 20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 64,
                height: 64,
                decoration: const BoxDecoration(
                  color: Color(0xFFFFF5E1),
                  shape: BoxShape.circle,
                ),
                child: const Icon(
                  Icons.delete_forever_outlined,
                  color: Color(0xFF9A6700),
                  size: 32,
                ),
              ),
              const SizedBox(height: 18),
              Text(
                'Delete this evidence?',
                style: Theme.of(
                  dialogContext,
                ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w800),
              ),
              const SizedBox(height: 10),
              Text(
                evidence.isPending
                    ? 'This local Evidence and its pending files will be removed from this device.'
                    : 'All versions in this group will be hidden. Your other evidence will not be affected.',
                textAlign: TextAlign.center,
                style: TextStyle(color: Color(0xFF64748B), height: 1.45),
              ),
              const SizedBox(height: 24),
              Row(
                children: [
                  Expanded(
                    child: OutlinedButton(
                      style: OutlinedButton.styleFrom(
                        foregroundColor: const Color(0xFF0F8061),
                        side: const BorderSide(color: Color(0xFF8BD8C0)),
                      ),
                      onPressed: () => Navigator.pop(dialogContext, false),
                      child: const Text('Keep evidence'),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: FilledButton.icon(
                      style: FilledButton.styleFrom(
                        backgroundColor: const Color(0xFF334155),
                        foregroundColor: Colors.white,
                      ),
                      onPressed: () => Navigator.pop(dialogContext, true),
                      icon: const Icon(Icons.delete_outline, size: 19),
                      label: const Text('Delete'),
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
    if (confirmed != true) return;
    setState(() => _deleting = true);
    try {
      await provider.delete(evidence.evidenceGroupId);
      if (mounted) Navigator.pop(context, true);
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          behavior: SnackBarBehavior.floating,
          content: Text('Could not delete evidence. Please try again.'),
        ),
      );
    } finally {
      if (mounted) setState(() => _deleting = false);
    }
  }

  Future<void> _toggleAudio(EvidenceAttachmentModel attachment) async {
    final provider = context.read<EvidenceProvider>();
    final media = context.read<EvidenceMediaProvider>();
    try {
      await media.togglePlayback(
        localPath: attachment.localFilePath,
        loadRemoteBytes: () async {
          var remoteAttachment = attachment;
          if (remoteAttachment.fileUrl.isEmpty) {
            await provider.reload();
            final refreshed = await provider.getDetail(widget.evidenceGroupId);
            remoteAttachment =
                refreshed.activeVersion.audioAttachment ?? attachment;
          }
          return provider.downloadFile(remoteAttachment.fileUrl);
        },
      );
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Could not play this audio evidence.')),
      );
    }
  }

  @override
  Widget build(BuildContext context) => Consumer<ConnectivityProvider>(
    builder: (context, connectivity, _) => Theme(
      data: evidenceTheme(context),
      child: connectivity.isOnline
          ? _buildOnline()
          : Scaffold(
              appBar: AppBar(
                flexibleSpace: const AppHeaderBackground(),
                title: const Text('Evidence Details'),
              ),
              body: const Center(
                child: Padding(
                  padding: EdgeInsets.all(32),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(
                        Icons.cloud_off_outlined,
                        size: 64,
                        color: Color(0xFF94A3B8),
                      ),
                      SizedBox(height: 12),
                      Text(
                        'Evidence details are unavailable offline.',
                        textAlign: TextAlign.center,
                      ),
                    ],
                  ),
                ),
              ),
            ),
    ),
  );

  Widget _buildOnline() => Scaffold(
    backgroundColor: AppPalette.ground,
    appBar: AppBar(
      flexibleSpace: const AppHeaderBackground(),
      title: const Text('Evidence Details'),
    ),
    body: FutureBuilder<EvidenceDetailModel>(
      future: _detail,
      builder: (context, snapshot) {
        if (snapshot.connectionState != ConnectionState.done) {
          return const Center(child: CircularProgressIndicator());
        }
        if (snapshot.hasError || !snapshot.hasData) {
          return Center(
            child: FilledButton.icon(
              onPressed: () => setState(_reload),
              icon: const Icon(Icons.refresh),
              label: const Text('Try again'),
            ),
          );
        }
        final detail = snapshot.data!;
        final evidence = detail.activeVersion;
        final media = context.watch<EvidenceMediaProvider>();
        return ListView(
          padding: const EdgeInsets.all(20),
          children: [
            if (evidence.isPending) ...[
              Container(
                padding: const EdgeInsets.all(14),
                decoration: BoxDecoration(
                  color: const Color(0xFFFFF5E1),
                  borderRadius: BorderRadius.circular(16),
                  border: Border.all(color: const Color(0xFFFFD58A)),
                ),
                child: const Row(
                  children: [
                    Icon(Icons.sync_rounded, color: Color(0xFF9A6700)),
                    SizedBox(width: 10),
                    Expanded(
                      child: Text(
                        'Saved on this device. You can review the audio while it uploads in the background.',
                        style: TextStyle(color: Color(0xFF7A5200)),
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 14),
            ],
            if (evidence.imageAttachments.isNotEmpty) ...[
              _EvidenceGallery(attachments: evidence.imageAttachments),
              const SizedBox(height: 12),
            ],
            if (evidence.audioAttachment case final audio?) ...[
              FilledButton.tonalIcon(
                onPressed: media.isLoadingAudio
                    ? null
                    : () => _toggleAudio(audio),
                icon: media.isLoadingAudio
                    ? const SizedBox.square(
                        dimension: 18,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : Icon(
                        media.isPlaying
                            ? Icons.stop_circle_outlined
                            : Icons.play_circle_outline,
                      ),
                label: Text(
                  media.isLoadingAudio
                      ? 'Loading audio...'
                      : media.isPlaying
                      ? 'Stop audio'
                      : 'Play audio evidence',
                ),
              ),
            ],
            const SizedBox(height: 20),
            Text(
              evidence.evidenceTitle,
              style: Theme.of(
                context,
              ).textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w800),
            ),
            const SizedBox(height: 16),
            _InfoRow(
              label: 'Content',
              value: evidence.description?.trim().isNotEmpty == true
                  ? evidence.description!.trim()
                  : 'No additional content.',
            ),
            _InfoRow(label: 'Created', value: _date(evidence.createdAt)),
            if (evidence.sosRequestId != null)
              _InfoRow(label: 'SOS request', value: evidence.sosRequestId!),
            const SizedBox(height: 24),
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(20),
                border: Border.all(color: const Color(0xFFDDE9E5)),
              ),
              child: Row(
                children: [
                  Expanded(
                    child: FilledButton.tonalIcon(
                      style: FilledButton.styleFrom(
                        minimumSize: const Size.fromHeight(50),
                        backgroundColor: const Color(0xFFD9FAED),
                        foregroundColor: const Color(0xFF087455),
                      ),
                      onPressed: _deleting || evidence.isPending
                          ? null
                          : () => _edit(evidence),
                      icon: const Icon(Icons.edit_outlined),
                      label: const Text(
                        'Edit',
                        style: TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: OutlinedButton.icon(
                      style: OutlinedButton.styleFrom(
                        minimumSize: const Size.fromHeight(50),
                        foregroundColor: const Color(0xFF334155),
                        side: const BorderSide(color: Color(0xFFCBD5E1)),
                      ),
                      onPressed: _deleting ? null : () => _delete(evidence),
                      icon: _deleting
                          ? const SizedBox.square(
                              dimension: 18,
                              child: CircularProgressIndicator(strokeWidth: 2),
                            )
                          : const Icon(Icons.delete_outline),
                      label: Text(
                        _deleting ? 'Deleting...' : 'Delete',
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 28),
            Text(
              'Version history',
              style: Theme.of(
                context,
              ).textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w800),
            ),
            const SizedBox(height: 8),
            ...detail.versionHistory.map(
              (version) => ListTile(
                contentPadding: EdgeInsets.zero,
                leading: Icon(
                  version.versionStatus == 'ACTIVE'
                      ? Icons.visibility_outlined
                      : Icons.visibility_off_outlined,
                ),
                title: Text('Version ${version.versionNumber}'),
                subtitle: Text(_date(version.createdAt)),
                trailing: Text(version.versionStatus),
              ),
            ),
          ],
        );
      },
    ),
  );
}

class _EvidenceGallery extends StatelessWidget {
  const _EvidenceGallery({required this.attachments});

  final List<EvidenceAttachmentModel> attachments;

  @override
  Widget build(BuildContext context) => SizedBox(
    height: 220,
    child: PageView.builder(
      itemCount: attachments.length,
      itemBuilder: (context, index) => Padding(
        padding: EdgeInsets.only(
          right: index == attachments.length - 1 ? 0 : 8,
        ),
        child: Stack(
          fit: StackFit.expand,
          children: [
            _EvidencePreview(attachment: attachments[index], height: 220),
            if (attachments.length > 1)
              Positioned(
                right: 12,
                top: 12,
                child: Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 6,
                  ),
                  decoration: BoxDecoration(
                    color: Colors.black54,
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    '${index + 1}/${attachments.length}',
                    style: const TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
              ),
          ],
        ),
      ),
    ),
  );
}

class _EvidencePreview extends StatelessWidget {
  const _EvidencePreview({required this.attachment, required this.height});

  final EvidenceAttachmentModel attachment;
  final double height;

  @override
  Widget build(BuildContext context) => ClipRRect(
    borderRadius: BorderRadius.circular(20),
    child: SizedBox(
      height: height,
      width: double.infinity,
      child: attachment.localFilePath != null
          ? Image.file(
              File(attachment.localFilePath!),
              fit: BoxFit.cover,
              errorBuilder: (_, _, _) => _placeholder(),
            )
          : attachment.fileUrl.startsWith('http')
          ? ProtectedEvidenceImage(
              url: attachment.fileUrl,
              fit: BoxFit.cover,
              errorBuilder: (_) => _placeholder(),
            )
          : _placeholder(),
    ),
  );

  Widget _placeholder() => Container(
    color: const Color(0xFFE7F5F0),
    child: Icon(Icons.image_outlined, size: 72, color: AppPalette.primaryDark),
  );
}

class _InfoRow extends StatelessWidget {
  const _InfoRow({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 5),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SizedBox(
          width: 92,
          child: Text(label, style: const TextStyle(color: Color(0xFF64748B))),
        ),
        Expanded(child: Text(value)),
      ],
    ),
  );
}

String _date(DateTime value) {
  final local = value.toLocal();
  String two(int number) => number.toString().padLeft(2, '0');
  return '${two(local.day)}/${two(local.month)}/${local.year} ${two(local.hour)}:${two(local.minute)}';
}
