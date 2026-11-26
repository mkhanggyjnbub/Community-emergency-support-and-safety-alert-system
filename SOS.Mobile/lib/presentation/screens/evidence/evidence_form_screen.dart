import 'dart:io';

import 'package:material_ui/material_ui.dart';
import 'package:path/path.dart' as path_util;
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../models/app_failure.dart';
import '../../../models/evidence_draft.dart';
import '../../../models/evidence_model.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/evidence_media_provider.dart';
import '../../../providers/evidence_provider.dart';
import 'evidence_theme.dart';
import 'protected_evidence_image.dart';

class EvidenceFormScreen extends StatelessWidget {
  const EvidenceFormScreen({super.key, this.initial});

  final EvidenceModel? initial;

  @override
  Widget build(BuildContext context) => ChangeNotifierProvider(
    create: (_) => EvidenceMediaProvider.device(),
    child: _EvidenceFormView(initial: initial),
  );
}

class _EvidenceFormView extends StatefulWidget {
  const _EvidenceFormView({this.initial});

  final EvidenceModel? initial;

  @override
  State<_EvidenceFormView> createState() => _EvidenceFormScreenState();
}

class _EvidenceFormScreenState extends State<_EvidenceFormView> {
  final _formKey = GlobalKey<FormState>();
  final Set<String> _removedAttachmentIds = {};
  late final TextEditingController _titleController;
  late final TextEditingController _descriptionController;
  bool _saving = false;

  bool get _editing => widget.initial != null;
  bool get _sosAttachmentsLocked =>
      widget.initial?.sourceType.toUpperCase() == 'SOS';
  List<EvidenceAttachmentModel> get _activeExisting =>
      widget.initial?.attachments
          .where(
            (item) =>
                !_removedAttachmentIds.contains(item.evidenceAttachmentId),
          )
          .toList(growable: false) ??
      const [];

  @override
  void initState() {
    super.initState();
    _titleController = TextEditingController(
      text: widget.initial?.evidenceTitle,
    );
    _descriptionController = TextEditingController(
      text: widget.initial?.description,
    );
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      if (!mounted) return;
      final media = context.read<EvidenceMediaProvider>();
      await media.resetCapture();
      await media.recoverLostImages(maximumCount: _remainingPhotoSlots(media));
    });
  }

  @override
  void dispose() {
    _titleController.dispose();
    _descriptionController.dispose();
    super.dispose();
  }

  int _attachmentCount(EvidenceMediaProvider media) {
    final imageCount =
        _activeExisting.where((item) => item.isImage).length +
        media.selectedImagePaths.length;
    final hasAudio =
        media.isRecording ||
        media.recordedAudioPath != null ||
        _activeExisting.any((item) => item.isAudio);
    return imageCount + (hasAudio ? 1 : 0);
  }

  int _remainingPhotoSlots(EvidenceMediaProvider media) =>
      5 - _attachmentCount(media);

  Future<void> _pickFromGallery() => _pickImage(fromCamera: false);

  Future<void> _takePhoto() => _pickImage(fromCamera: true);

  Future<void> _pickImage({required bool fromCamera}) async {
    if (_sosAttachmentsLocked) return;
    final media = context.read<EvidenceMediaProvider>();
    final remaining = _remainingPhotoSlots(media);
    if (remaining <= 0) {
      _showMessage('An Evidence can contain at most 5 attachments.');
      return;
    }
    try {
      if (fromCamera) {
        await media.takePhoto(maximumAdditionalCount: remaining);
      } else {
        await media.pickFromGallery(maximumAdditionalCount: remaining);
      }
    } catch (_) {
      if (mounted) _showMessage('Unable to open the camera or photo library.');
    }
  }

  Future<void> _toggleRecording() async {
    if (_saving || _sosAttachmentsLocked) return;
    final media = context.read<EvidenceMediaProvider>();
    try {
      if (media.isRecording) {
        await media.stopRecording();
        return;
      }
      final hasExistingAudio = _activeExisting.any((item) => item.isAudio);
      if (_attachmentCount(media) >= 5 &&
          !hasExistingAudio &&
          media.recordedAudioPath == null) {
        _showMessage('Remove a photo before adding an audio recording.');
        return;
      }
      if (!await media.startRecording() && mounted) {
        _showMessage('Microphone permission is required to record audio.');
      }
    } catch (_) {
      if (mounted) _showMessage('Unable to record audio.');
    }
  }

  Future<void> _playAudio({
    String? localPath,
    EvidenceAttachmentModel? remote,
  }) async {
    try {
      await context.read<EvidenceMediaProvider>().togglePlayback(
        localPath: localPath,
        loadRemoteBytes: () {
          if (remote == null) throw StateError('Audio file is unavailable.');
          return context.read<EvidenceProvider>().downloadFile(remote.fileUrl);
        },
      );
    } catch (_) {
      if (mounted) _showMessage('Could not play this audio recording.');
    }
  }

  Future<void> _submit() async {
    final media = context.read<EvidenceMediaProvider>();
    if (!_formKey.currentState!.validate() || _saving) return;
    if (media.isRecording) {
      _showMessage('Stop the recording before saving.');
      return;
    }
    final retained = _activeExisting
        .where((item) => !(media.recordedAudioPath != null && item.isAudio))
        .toList(growable: false);
    final localPaths = [...media.selectedImagePaths];
    if (media.recordedAudioPath case final audioPath?) {
      localPaths.add(audioPath);
    }
    if (retained.isEmpty && localPaths.isEmpty) {
      _showMessage('Add at least one photo or audio recording.');
      return;
    }
    if (retained.length + localPaths.length > 5) {
      _showMessage('An Evidence can contain at most 5 attachments.');
      return;
    }

    setState(() => _saving = true);
    try {
      final result = await context.read<EvidenceProvider>().save(
        EvidenceDraft(
          title: _titleController.text,
          description: _descriptionController.text,
          localFilePaths: localPaths,
          retainedAttachments: retained,
          initial: widget.initial,
        ),
      );
      if (mounted) Navigator.pop(context, result);
    } catch (error) {
      if (mounted) {
        _showMessage(
          error is AppFailure
              ? error.message
              : 'Could not save evidence on this device. Please try again.',
        );
      }
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  void _showMessage(String message) => ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));

  @override
  Widget build(BuildContext context) {
    final media = context.watch<EvidenceMediaProvider>();
    final existingImages = _activeExisting.where((item) => item.isImage);
    final existingAudio = _activeExisting
        .where((item) => item.isAudio)
        .firstOrNull;
    final count = _attachmentCount(media);

    return Theme(
      data: evidenceTheme(context),
      child: Scaffold(
        backgroundColor: AppPalette.ground,
        appBar: AppBar(
          flexibleSpace: const AppHeaderBackground(),
          title: Text(_editing ? 'Edit Evidence' : 'Create Evidence'),
        ),
        body: Form(
          key: _formKey,
          child: ListView(
            padding: const EdgeInsets.fromLTRB(20, 18, 20, 32),
            children: [
              if (!context.watch<ConnectivityProvider>().isOnline) ...[
                const _OfflineNotice(),
                const SizedBox(height: 20),
              ],
              const _FieldLabel(
                icon: Icons.sell_outlined,
                label: 'Evidence name',
              ),
              const SizedBox(height: 10),
              TextFormField(
                controller: _titleController,
                maxLength: 150,
                decoration: _fieldDecoration(
                  hint: 'Enter evidence name',
                  counterText: '',
                ),
                validator: (value) => value == null || value.trim().isEmpty
                    ? 'Enter an evidence name.'
                    : null,
              ),
              const SizedBox(height: 20),
              const _FieldLabel(
                icon: Icons.notes_rounded,
                label: 'Description',
                suffix: 'optional',
              ),
              const SizedBox(height: 10),
              TextFormField(
                controller: _descriptionController,
                minLines: 3,
                maxLines: 5,
                decoration: _fieldDecoration(
                  hint: 'Add a description (optional)',
                ),
              ),
              const SizedBox(height: 22),
              Container(
                padding: const EdgeInsets.all(16),
                decoration: BoxDecoration(
                  color: const Color(0xFFEAF8F3),
                  borderRadius: BorderRadius.circular(24),
                  border: Border.all(color: const Color(0xFFD2ECE3)),
                ),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      children: [
                        const Icon(
                          Icons.attach_file_rounded,
                          color: AppPalette.primaryDark,
                        ),
                        const SizedBox(width: 8),
                        Text(
                          'Attachments ($count/5)',
                          style: const TextStyle(
                            fontSize: 18,
                            fontWeight: FontWeight.w800,
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 14),
                    if (_sosAttachmentsLocked)
                      const _LockedSosAttachmentsNotice()
                    else ...[
                      Row(
                        children: [
                          Expanded(
                            child: _AttachmentAction(
                              icon: Icons.add_photo_alternate_outlined,
                              label: 'Add photo',
                              onPressed:
                                  _saving ||
                                      media.isRecording ||
                                      _remainingPhotoSlots(media) <= 0
                                  ? null
                                  : _pickFromGallery,
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: _AttachmentAction(
                              icon: Icons.camera_alt_outlined,
                              label: 'Take photo',
                              filled: true,
                              onPressed:
                                  _saving ||
                                      media.isRecording ||
                                      _remainingPhotoSlots(media) <= 0
                                  ? null
                                  : _takePhoto,
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 10),
                      SizedBox(
                        width: double.infinity,
                        child: _AttachmentAction(
                          icon: media.isRecording
                              ? Icons.stop_circle_outlined
                              : Icons.mic_none_rounded,
                          label: media.isRecording
                              ? 'Stop ${_formatDuration(media.recordingDuration)}'
                              : 'Record audio',
                          filled: true,
                          onPressed: _saving ? null : _toggleRecording,
                        ),
                      ),
                    ],
                    if (count == 0) ...[
                      const SizedBox(height: 14),
                      const _EmptyAttachments(),
                    ],
                    for (final attachment in existingImages) ...[
                      const SizedBox(height: 12),
                      _AttachmentCard(
                        leading: ClipRRect(
                          borderRadius: BorderRadius.circular(12),
                          child: ProtectedEvidenceImage(
                            url: attachment.fileUrl,
                            fit: BoxFit.cover,
                            errorBuilder: (_) => _imageFallback(),
                          ),
                        ),
                        title: 'Photo ${attachment.sortOrder + 1}',
                        subtitle:
                            'IMAGE · ${_formatBytes(attachment.fileSizeBytes)}',
                        onRemove: _sosAttachmentsLocked
                            ? null
                            : () => setState(
                                () => _removedAttachmentIds.add(
                                  attachment.evidenceAttachmentId,
                                ),
                              ),
                      ),
                    ],
                    for (
                      var index = 0;
                      index < media.selectedImagePaths.length;
                      index++
                    ) ...[
                      const SizedBox(height: 12),
                      _LocalImageCard(
                        path: media.selectedImagePaths[index],
                        index: index,
                        fileSize: media.localFileSize(
                          media.selectedImagePaths[index],
                        ),
                        onRemove: () => media.removeSelectedImageAt(index),
                      ),
                    ],
                    if (media.isRecording) ...[
                      const SizedBox(height: 12),
                      _RecordingCard(duration: media.recordingDuration),
                    ] else if (media.recordedAudioPath case final path?) ...[
                      const SizedBox(height: 12),
                      _AudioCard(
                        title: 'Audio recording',
                        subtitle: _formatDuration(media.recordingDuration),
                        isPlaying: media.isPlaying,
                        isLoading: media.isLoadingAudio,
                        onPlay: () => _playAudio(localPath: path),
                        onRemove: media.removeRecordedAudio,
                      ),
                    ] else if (existingAudio != null) ...[
                      const SizedBox(height: 12),
                      _AudioCard(
                        title: 'Audio recording',
                        subtitle: _formatBytes(existingAudio.fileSizeBytes),
                        isPlaying: media.isPlaying,
                        isLoading: media.isLoadingAudio,
                        onPlay: () => _playAudio(remote: existingAudio),
                        onRemove: _sosAttachmentsLocked
                            ? null
                            : () => setState(
                                () => _removedAttachmentIds.add(
                                  existingAudio.evidenceAttachmentId,
                                ),
                              ),
                      ),
                    ],
                  ],
                ),
              ),
              const SizedBox(height: 22),
              SizedBox(
                height: 56,
                child: FilledButton.icon(
                  onPressed: _saving ? null : _submit,
                  style: FilledButton.styleFrom(
                    backgroundColor: const Color(0xFF08A878),
                    foregroundColor: Colors.white,
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(18),
                    ),
                  ),
                  icon: _saving
                      ? const SizedBox.square(
                          dimension: 18,
                          child: CircularProgressIndicator(strokeWidth: 2),
                        )
                      : const Icon(Icons.check_circle_outline_rounded),
                  label: Text(
                    _saving
                        ? 'Saving securely...'
                        : _editing
                        ? 'Save as new version'
                        : 'Save Evidence',
                    style: const TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w800,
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
}

InputDecoration _fieldDecoration({required String hint, String? counterText}) =>
    InputDecoration(
      hintText: hint,
      counterText: counterText,
      filled: true,
      fillColor: Colors.white,
      contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 16),
      border: OutlineInputBorder(
        borderRadius: BorderRadius.circular(16),
        borderSide: const BorderSide(color: Color(0xFFD8E2DF)),
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(16),
        borderSide: const BorderSide(color: Color(0xFFD8E2DF)),
      ),
    );

class _FieldLabel extends StatelessWidget {
  const _FieldLabel({required this.icon, required this.label, this.suffix});
  final IconData icon;
  final String label;
  final String? suffix;

  @override
  Widget build(BuildContext context) => Row(
    children: [
      Icon(icon, color: AppPalette.primaryDark, size: 23),
      const SizedBox(width: 10),
      Text(
        label,
        style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
      ),
      if (suffix != null)
        Text(' ($suffix)', style: const TextStyle(color: Color(0xFF64748B))),
    ],
  );
}

class _AttachmentAction extends StatelessWidget {
  const _AttachmentAction({
    required this.icon,
    required this.label,
    required this.onPressed,
    this.filled = false,
  });
  final IconData icon;
  final String label;
  final VoidCallback? onPressed;
  final bool filled;

  @override
  Widget build(BuildContext context) => SizedBox(
    height: 50,
    child: filled
        ? FilledButton.tonalIcon(
            onPressed: onPressed,
            icon: Icon(icon),
            label: Text(label, maxLines: 1),
          )
        : OutlinedButton.icon(
            onPressed: onPressed,
            style: OutlinedButton.styleFrom(backgroundColor: Colors.white),
            icon: Icon(icon),
            label: Text(label, maxLines: 1),
          ),
  );
}

class _AttachmentCard extends StatelessWidget {
  const _AttachmentCard({
    required this.leading,
    required this.title,
    required this.subtitle,
    this.onRemove,
  });
  final Widget leading;
  final String title;
  final String subtitle;
  final VoidCallback? onRemove;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(10),
    decoration: BoxDecoration(
      color: Colors.white,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFDCE8E4)),
    ),
    child: Row(
      children: [
        SizedBox(width: 58, height: 58, child: leading),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                title,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(fontWeight: FontWeight.w800),
              ),
              const SizedBox(height: 4),
              Text(
                subtitle,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(color: Color(0xFF64748B), fontSize: 12),
              ),
            ],
          ),
        ),
        if (onRemove != null)
          IconButton(
            tooltip: 'Remove attachment',
            onPressed: onRemove,
            icon: const Icon(Icons.close_rounded, color: Color(0xFF64748B)),
          ),
      ],
    ),
  );
}

class _LocalImageCard extends StatelessWidget {
  const _LocalImageCard({
    required this.path,
    required this.index,
    required this.fileSize,
    required this.onRemove,
  });
  final String path;
  final int index;
  final Future<int> fileSize;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) => FutureBuilder<int>(
    future: fileSize,
    builder: (context, snapshot) => _AttachmentCard(
      leading: ClipRRect(
        borderRadius: BorderRadius.circular(12),
        child: Image.file(
          File(path),
          fit: BoxFit.cover,
          errorBuilder: (_, _, _) => _imageFallback(),
        ),
      ),
      title: 'Photo ${index + 1}',
      subtitle:
          '${_extension(path)} · ${snapshot.hasData ? _formatBytes(snapshot.data!) : 'Reading size...'}',
      onRemove: onRemove,
    ),
  );
}

class _AudioCard extends StatelessWidget {
  const _AudioCard({
    required this.title,
    required this.subtitle,
    required this.isPlaying,
    required this.isLoading,
    required this.onPlay,
    this.onRemove,
  });
  final String title;
  final String subtitle;
  final bool isPlaying;
  final bool isLoading;
  final VoidCallback onPlay;
  final VoidCallback? onRemove;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(10),
    decoration: BoxDecoration(
      color: Colors.white,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFDCE8E4)),
    ),
    child: Row(
      children: [
        IconButton.filledTonal(
          onPressed: isLoading ? null : onPlay,
          icon: isLoading
              ? const SizedBox.square(
                  dimension: 18,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : Icon(isPlaying ? Icons.stop_rounded : Icons.play_arrow_rounded),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(title, style: const TextStyle(fontWeight: FontWeight.w800)),
              const SizedBox(height: 4),
              Text(subtitle, style: const TextStyle(color: Color(0xFF64748B))),
            ],
          ),
        ),
        if (onRemove != null)
          IconButton(
            tooltip: 'Remove attachment',
            onPressed: onRemove,
            icon: const Icon(Icons.close_rounded, color: Color(0xFF64748B)),
          ),
      ],
    ),
  );
}

class _RecordingCard extends StatelessWidget {
  const _RecordingCard({required this.duration});
  final Duration duration;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(14),
    decoration: BoxDecoration(
      color: Colors.white,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFFFD58A)),
    ),
    child: Row(
      children: [
        const Icon(Icons.mic_rounded, color: Color(0xFFF59E0B)),
        const SizedBox(width: 10),
        const Expanded(
          child: Text(
            'Recording audio...',
            style: TextStyle(fontWeight: FontWeight.w800),
          ),
        ),
        Text(
          _formatDuration(duration),
          style: const TextStyle(
            color: Color(0xFF9A6700),
            fontWeight: FontWeight.w700,
          ),
        ),
      ],
    ),
  );
}

class _EmptyAttachments extends StatelessWidget {
  const _EmptyAttachments();
  @override
  Widget build(BuildContext context) => Container(
    width: double.infinity,
    padding: const EdgeInsets.symmetric(vertical: 20),
    decoration: BoxDecoration(
      color: const Color(0x80FFFFFF),
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFD8E8E2)),
    ),
    child: const Column(
      children: [
        Icon(Icons.add_to_photos_outlined, color: Color(0xFF7AA597), size: 34),
        SizedBox(height: 7),
        Text(
          'No attachments yet',
          style: TextStyle(fontWeight: FontWeight.w700),
        ),
        SizedBox(height: 4),
        Text(
          'Choose a photo, take a new one, or record audio.',
          textAlign: TextAlign.center,
          style: TextStyle(color: Color(0xFF64748B), fontSize: 12),
        ),
      ],
    ),
  );
}

class _LockedSosAttachmentsNotice extends StatelessWidget {
  const _LockedSosAttachmentsNotice();

  @override
  Widget build(BuildContext context) => Container(
    key: const Key('sos-evidence-attachments-locked'),
    width: double.infinity,
    padding: const EdgeInsets.all(12),
    decoration: BoxDecoration(
      color: Colors.white,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFD8E8E2)),
    ),
    child: const Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(Icons.lock_outline_rounded, color: AppPalette.primaryDark),
        SizedBox(width: 10),
        Expanded(
          child: Text(
            'Photos and audio captured during SOS are locked. You can only edit the name and description.',
            style: TextStyle(color: Color(0xFF47645B), height: 1.35),
          ),
        ),
      ],
    ),
  );
}

class _OfflineNotice extends StatelessWidget {
  const _OfflineNotice();
  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(14),
    decoration: BoxDecoration(
      color: const Color(0xFFFFF5E1),
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: const Color(0xFFFFD58A)),
    ),
    child: const Row(
      children: [
        Icon(Icons.cloud_off_outlined, color: Color(0xFF9A6700)),
        SizedBox(width: 10),
        Expanded(
          child: Text(
            'Offline: files are saved safely on this device and uploaded later.',
            style: TextStyle(color: Color(0xFF7A5200)),
          ),
        ),
      ],
    ),
  );
}

Widget _imageFallback() => Container(
  color: const Color(0xFFE7F5F0),
  alignment: Alignment.center,
  child: const Icon(Icons.broken_image_outlined, color: AppPalette.primaryDark),
);

String _extension(String filePath) {
  final extension = path_util.extension(filePath).replaceFirst('.', '');
  return extension.isEmpty ? 'IMAGE' : extension.toUpperCase();
}

String _formatBytes(int bytes) {
  if (bytes < 1024) return '$bytes B';
  if (bytes < 1024 * 1024) return '${(bytes / 1024).toStringAsFixed(1)} KB';
  return '${(bytes / (1024 * 1024)).toStringAsFixed(1)} MB';
}

String _formatDuration(Duration duration) {
  final minutes = duration.inMinutes.toString().padLeft(2, '0');
  final seconds = (duration.inSeconds % 60).toString().padLeft(2, '0');
  return '$minutes:$seconds';
}
