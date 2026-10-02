import 'dart:async';

import 'package:flutter/foundation.dart';

<<<<<<< HEAD
import '../data/repositories/evidence_media_repository.dart';
import '../models/evidence_media.dart';

class EvidenceMediaProvider extends ChangeNotifier {
  EvidenceMediaProvider(this._repository) {
    _playbackSubscription = _repository.onPlaybackComplete.listen((_) {
=======
import '../services/evidence_media_service.dart';

class EvidenceMediaProvider extends ChangeNotifier {
  EvidenceMediaProvider(this._service) {
    _playbackSubscription = _service.onPlaybackComplete.listen((_) {
>>>>>>> origin/develop
      isPlaying = false;
      notifyListeners();
    });
  }

  factory EvidenceMediaProvider.device() =>
<<<<<<< HEAD
      EvidenceMediaProvider(DeviceEvidenceMediaRepository());

  final EvidenceMediaRepository _repository;
=======
      EvidenceMediaProvider(DeviceEvidenceMediaService());

  final EvidenceMediaService _service;
>>>>>>> origin/develop
  late final StreamSubscription<void> _playbackSubscription;
  final List<String> selectedImagePaths = [];
  String? recordedAudioPath;
  Duration recordingDuration = Duration.zero;
  bool isRecording = false;
  bool isLoadingAudio = false;
  bool isPlaying = false;
  Timer? _recordingTimer;
<<<<<<< HEAD
  bool _disposed = false;
=======
>>>>>>> origin/develop

  Future<void> resetCapture() async {
    if (isRecording) await stopRecording();
    await stopPlayback();
    final oldRecording = recordedAudioPath;
    selectedImagePaths.clear();
    recordedAudioPath = null;
    recordingDuration = Duration.zero;
    if (oldRecording != null) {
<<<<<<< HEAD
      await _repository.deleteTemporaryFile(oldRecording);
=======
      await _service.deleteTemporaryFile(oldRecording);
>>>>>>> origin/develop
    }
    notifyListeners();
  }

  Future<void> recoverLostImages({required int maximumCount}) async {
<<<<<<< HEAD
    final paths = await _repository.recoverLostImages();
=======
    final paths = await _service.recoverLostImages();
>>>>>>> origin/develop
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
<<<<<<< HEAD
    final paths = await _repository.pickImages(source);
=======
    final paths = await _service.pickImages(source);
>>>>>>> origin/develop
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
<<<<<<< HEAD
    if (!await _repository.hasMicrophonePermission()) return false;
    await stopPlayback();
    final oldRecording = recordedAudioPath;
    if (oldRecording != null) {
      await _repository.deleteTemporaryFile(oldRecording);
    }
    await _repository.startRecording();
=======
    if (!await _service.hasMicrophonePermission()) return false;
    await stopPlayback();
    final oldRecording = recordedAudioPath;
    if (oldRecording != null) {
      await _service.deleteTemporaryFile(oldRecording);
    }
    await _service.startRecording();
>>>>>>> origin/develop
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
<<<<<<< HEAD
    recordedAudioPath = await _repository.stopRecording();
=======
    recordedAudioPath = await _service.stopRecording();
>>>>>>> origin/develop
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
<<<<<<< HEAD
    if (path != null) await _repository.deleteTemporaryFile(path);
    notifyListeners();
  }

  Future<int> localFileSize(String path) => _repository.localFileSize(path);
=======
    if (path != null) await _service.deleteTemporaryFile(path);
    notifyListeners();
  }

  Future<int> localFileSize(String path) => _service.localFileSize(path);
>>>>>>> origin/develop

  Future<void> togglePlayback({
    String? localPath,
    required Future<List<int>> Function() loadRemoteBytes,
  }) async {
    if (isLoadingAudio) return;
    if (isPlaying) {
<<<<<<< HEAD
      await _repository.stopAudio();
=======
      await _service.stopAudio();
>>>>>>> origin/develop
      isPlaying = false;
      notifyListeners();
      return;
    }
    isLoadingAudio = true;
    notifyListeners();
    try {
<<<<<<< HEAD
      if (localPath != null && await _repository.localFileExists(localPath)) {
        await _repository.playLocalAudio(localPath);
      } else {
        await _repository.playAudioBytes(await loadRemoteBytes());
=======
      if (localPath != null && await _service.localFileExists(localPath)) {
        await _service.playLocalAudio(localPath);
      } else {
        await _service.playAudioBytes(await loadRemoteBytes());
>>>>>>> origin/develop
      }
      isPlaying = true;
    } finally {
      isLoadingAudio = false;
      notifyListeners();
    }
  }

  Future<void> stopPlayback() async {
<<<<<<< HEAD
    await _repository.stopAudio();
=======
    await _service.stopAudio();
>>>>>>> origin/develop
    isPlaying = false;
    notifyListeners();
  }

  @override
<<<<<<< HEAD
  void notifyListeners() {
    if (!_disposed) super.notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
=======
  void dispose() {
>>>>>>> origin/develop
    _recordingTimer?.cancel();
    unawaited(_disposeResources());
    super.dispose();
  }

  Future<void> _disposeResources() async {
    String? temporaryRecording = recordedAudioPath;
    if (isRecording) {
<<<<<<< HEAD
      temporaryRecording = await _repository.stopRecording();
    }
    await _repository.stopAudio();
    if (temporaryRecording != null) {
      await _repository.deleteTemporaryFile(temporaryRecording);
    }
    await _playbackSubscription.cancel();
    await _repository.dispose();
=======
      temporaryRecording = await _service.stopRecording();
    }
    await _service.stopAudio();
    if (temporaryRecording != null) {
      await _service.deleteTemporaryFile(temporaryRecording);
    }
    await _playbackSubscription.cancel();
    await _service.dispose();
>>>>>>> origin/develop
  }
}
