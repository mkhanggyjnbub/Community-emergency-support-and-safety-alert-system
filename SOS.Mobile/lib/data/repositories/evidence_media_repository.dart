import '../../models/evidence_media.dart';
import '../../services/evidence_media_service.dart';

abstract interface class EvidenceMediaRepository {
  Stream<void> get onPlaybackComplete;

  Future<List<String>> recoverLostImages();

  Future<List<String>> pickImages(EvidenceImageSource source);

  Future<bool> hasMicrophonePermission();

  Future<void> startRecording();

  Future<String?> stopRecording();

  Future<bool> localFileExists(String path);

  Future<int> localFileSize(String path);

  Future<void> deleteTemporaryFile(String path);

  Future<void> playLocalAudio(String path);

  Future<void> playAudioBytes(List<int> bytes);

  Future<void> stopAudio();

  Future<void> dispose();
}

class DeviceEvidenceMediaRepository implements EvidenceMediaRepository {
  DeviceEvidenceMediaRepository({EvidenceMediaService? service})
    : _service = service ?? DeviceEvidenceMediaService();

  final EvidenceMediaService _service;

  @override
  Stream<void> get onPlaybackComplete => _service.onPlaybackComplete;

  @override
  Future<List<String>> recoverLostImages() => _service.recoverLostImages();

  @override
  Future<List<String>> pickImages(EvidenceImageSource source) =>
      _service.pickImages(source);

  @override
  Future<bool> hasMicrophonePermission() => _service.hasMicrophonePermission();

  @override
  Future<void> startRecording() => _service.startRecording();

  @override
  Future<String?> stopRecording() => _service.stopRecording();

  @override
  Future<bool> localFileExists(String path) => _service.localFileExists(path);

  @override
  Future<int> localFileSize(String path) => _service.localFileSize(path);

  @override
  Future<void> deleteTemporaryFile(String path) =>
      _service.deleteTemporaryFile(path);

  @override
  Future<void> playLocalAudio(String path) => _service.playLocalAudio(path);

  @override
  Future<void> playAudioBytes(List<int> bytes) =>
      _service.playAudioBytes(bytes);

  @override
  Future<void> stopAudio() => _service.stopAudio();

  @override
  Future<void> dispose() => _service.dispose();
}
