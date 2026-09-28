import 'dart:io';

import 'package:path_provider/path_provider.dart';
import 'package:record/record.dart';

import '../data/repositories/evidence_repository.dart';
import '../models/evidence_draft.dart';

abstract interface class SosEvidenceRecorder {
  bool get isRecording;

  Future<bool> requestPermission();

  Future<bool> start();

  Future<void> stopAndSave({
    required String ownerUserId,
    required String sosRequestId,
  });

  Future<void> cancel();

  Future<void> dispose();
}

class LocalSosEvidenceRecorder implements SosEvidenceRecorder {
  LocalSosEvidenceRecorder(this._evidenceRepository);

  final EvidenceRepository _evidenceRepository;
  final AudioRecorder _recorder = AudioRecorder();
  String? _recordingPath;

  @override
  bool get isRecording => _recordingPath != null;

  @override
  Future<bool> requestPermission() => _recorder.hasPermission(request: true);

  @override
  Future<bool> start() async {
    if (isRecording) return true;
    if (!await _recorder.hasPermission(request: false)) return false;

    final temporaryDirectory = await getTemporaryDirectory();
    final path =
        '${temporaryDirectory.path}${Platform.pathSeparator}sos_audio_${DateTime.now().microsecondsSinceEpoch}.m4a';
    await _recorder.start(
      const RecordConfig(encoder: AudioEncoder.aacLc),
      path: path,
    );
    _recordingPath = path;
    return true;
  }

  @override
  Future<void> stopAndSave({
    required String ownerUserId,
    required String sosRequestId,
  }) async {
    final expectedPath = _recordingPath;
    if (expectedPath == null) return;
    _recordingPath = null;
    final stoppedPath = await _recorder.stop();
    final path = stoppedPath ?? expectedPath;
    final file = File(path);
    try {
      if (!await file.exists() || await file.length() == 0) {
        throw StateError('The SOS audio recording is empty.');
      }
      final now = DateTime.now();
      await _evidenceRepository.save(
        ownerUserId,
        EvidenceDraft(
          title: 'SOS audio ${_formatTimestamp(now)}',
          description: 'Audio recorded automatically during an SOS event.',
          localFilePaths: [path],
          localSosId: sosRequestId,
          sosRequestId: sosRequestId,
          sourceType: 'SOS',
        ),
      );
    } finally {
      if (await file.exists()) await file.delete();
    }
  }

  @override
  Future<void> cancel() async {
    final expectedPath = _recordingPath;
    if (expectedPath == null) return;
    _recordingPath = null;
    final stoppedPath = await _recorder.stop();
    final path = stoppedPath ?? expectedPath;
    final file = File(path);
    if (await file.exists()) await file.delete();
  }

  @override
  Future<void> dispose() async {
    await cancel();
    await _recorder.dispose();
  }

  String _formatTimestamp(DateTime value) {
    String two(int number) => number.toString().padLeft(2, '0');
    return '${two(value.day)}/${two(value.month)}/${value.year} '
        '${two(value.hour)}:${two(value.minute)}';
  }
}
