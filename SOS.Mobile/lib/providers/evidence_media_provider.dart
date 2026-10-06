import 'dart:async';

import 'package:flutter/foundation.dart';

import '../models/evidence_media.dart';
import '../services/evidence_media_service.dart';

class EvidenceMediaProvider extends ChangeNotifier {
  EvidenceMediaProvider(this._service) {
    _playbackSubscription = _service.onPlaybackComplete.listen((_) {
      isPlaying = false;
      notifyListeners();
    });
  }

  factory EvidenceMediaProvider.device() =>
      EvidenceMediaProvider(DeviceEvidenceMediaService());

  final EvidenceMediaService _service;
  late final StreamSubscription<void> _playbackSubscription;
  final List<String> selectedImagePaths = [];
  String? recordedAudioPath;
  Duration recordingDuration = Duration.zero;
  bool isRecording = false;
  bool isLoadingAudio = false;
  bool isPlaying = false;
  Timer? _recordingTimer;

  Future<void> resetCapture() async {
    if (isRecording) await stopRecording();
    await stopPlayback();
    final oldRecording = recordedAudioPath;
    selectedImagePaths.clear();
    recordedAudioPath = null;
    recordingDuration = Duration.zero;
    if (oldRecording != null) {
      await _service.deleteTemporaryFile(oldRecording);
    }
    notifyListeners();
  }

  Future<void> recoverLostImages({required int maximumCount}) async {
    final paths = await _service.recoverLostImages();
    if (paths.isEmpty) return;
    selectedImagePaths
      ..clear()
      ..addAll(paths.take(maximumCount));
    notifyListeners();
  }

  Future<int> pickImages(
    EvidenceImageSource source, {
    required int maximumAdditionalCount,
  }) async {
    if (maximumAdditionalCount <= 0) return 0;
    final paths = await _service.pickImages(source);
    final accepted = paths.take(maximumAdditionalCount).toList();
    selectedImagePaths.addAll(accepted);
    notifyListeners();
    return accepted.length;
  }

  Future<int> pickFromGallery({required int maximumAdditionalCount}) =>
      pickImages(
        EvidenceImageSource.gallery,
        maximumAdditionalCount: maximumAdditionalCount,
      );

  Future<int> takePhoto({required int maximumAdditionalCount}) => pickImages(
    EvidenceImageSource.camera,
    maximumAdditionalCount: maximumAdditionalCount,
  );

  Future<bool> startRecording() async {
    if (isRecording) return true;
    if (!await _service.hasMicrophonePermission()) return false;
    await stopPlayback();
    final oldRecording = recordedAudioPath;
    if (oldRecording != null) {
      await _service.deleteTemporaryFile(oldRecording);
    }
    await _service.startRecording();
    recordedAudioPath = null;
    recordingDuration = Duration.zero;
    isRecording = true;
    _recordingTimer?.cancel();
    _recordingTimer = Timer.periodic(const Duration(seconds: 1), (_) {
      recordingDuration += const Duration(seconds: 1);
      notifyListeners();
    });
    notifyListeners();
    return true;
  }

  Future<void> stopRecording() async {
    if (!isRecording) return;
    recordedAudioPath = await _service.stopRecording();
    _recordingTimer?.cancel();
    isRecording = false;
    notifyListeners();
  }

  void removeSelectedImageAt(int index) {
    if (index < 0 || index >= selectedImagePaths.length) return;
    selectedImagePaths.removeAt(index);
    notifyListeners();
  }

  Future<void> removeRecordedAudio() async {
    if (isRecording) await stopRecording();
    await stopPlayback();
    final path = recordedAudioPath;
    recordedAudioPath = null;
    recordingDuration = Duration.zero;
    if (path != null) await _service.deleteTemporaryFile(path);
    notifyListeners();
  }

  Future<int> localFileSize(String path) => _service.localFileSize(path);

  Future<void> togglePlayback({
    String? localPath,
    required Future<List<int>> Function() loadRemoteBytes,
  }) async {
    if (isLoadingAudio) return;
    if (isPlaying) {
      await _service.stopAudio();
      isPlaying = false;
      notifyListeners();
      return;
    }
    isLoadingAudio = true;
    notifyListeners();
    try {
      if (localPath != null && await _service.localFileExists(localPath)) {
        await _service.playLocalAudio(localPath);
      } else {
        await _service.playAudioBytes(await loadRemoteBytes());
      }
      isPlaying = true;
    } finally {
      isLoadingAudio = false;
      notifyListeners();
    }
  }

  Future<void> stopPlayback() async {
    await _service.stopAudio();
    isPlaying = false;
    notifyListeners();
  }

  @override
  void dispose() {
    _recordingTimer?.cancel();
    unawaited(_disposeResources());
    super.dispose();
  }

  Future<void> _disposeResources() async {
    String? temporaryRecording = recordedAudioPath;
    if (isRecording) {
      temporaryRecording = await _service.stopRecording();
    }
    await _service.stopAudio();
    if (temporaryRecording != null) {
      await _service.deleteTemporaryFile(temporaryRecording);
    }
    await _playbackSubscription.cancel();
    await _service.dispose();
  }
}
