import 'dart:io';
import 'dart:typed_data';

import 'package:audioplayers/audioplayers.dart';
import 'package:image_picker/image_picker.dart';
import 'package:path_provider/path_provider.dart';
import 'package:record/record.dart';

<<<<<<< HEAD
import '../models/evidence_media.dart';
=======
enum EvidenceImageSource { gallery, camera }
>>>>>>> origin/develop

abstract interface class EvidenceMediaService {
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

class DeviceEvidenceMediaService implements EvidenceMediaService {
  DeviceEvidenceMediaService({
    ImagePicker? imagePicker,
    AudioRecorder? audioRecorder,
    AudioPlayer? audioPlayer,
  }) : _imagePicker = imagePicker ?? ImagePicker(),
       _audioRecorder = audioRecorder ?? AudioRecorder(),
       _audioPlayer = audioPlayer ?? AudioPlayer();

  final ImagePicker _imagePicker;
  final AudioRecorder _audioRecorder;
  final AudioPlayer _audioPlayer;

  @override
  Stream<void> get onPlaybackComplete => _audioPlayer.onPlayerComplete;

  @override
  Future<List<String>> recoverLostImages() async {
    final response = await _imagePicker.retrieveLostData();
    return response.files?.map((file) => file.path).toList(growable: false) ??
        const [];
  }

  @override
  Future<List<String>> pickImages(EvidenceImageSource source) async {
    if (source == EvidenceImageSource.gallery) {
      final images = await _imagePicker.pickMultiImage(
        imageQuality: 90,
        maxWidth: 2400,
      );
      return images.map((image) => image.path).toList(growable: false);
    }
    final image = await _imagePicker.pickImage(
      source: ImageSource.camera,
      imageQuality: 90,
      maxWidth: 2400,
    );
    return image == null ? const [] : [image.path];
  }

  @override
  Future<bool> hasMicrophonePermission() =>
      _audioRecorder.hasPermission(request: true);

  @override
  Future<void> startRecording() async {
    final temporaryDirectory = await getTemporaryDirectory();
    final path =
        '${temporaryDirectory.path}${Platform.pathSeparator}evidence_${DateTime.now().millisecondsSinceEpoch}.m4a';
    await _audioRecorder.start(
      const RecordConfig(encoder: AudioEncoder.aacLc),
      path: path,
    );
  }

  @override
  Future<String?> stopRecording() => _audioRecorder.stop();

  @override
  Future<bool> localFileExists(String path) => File(path).exists();

  @override
  Future<int> localFileSize(String path) => File(path).length();

  @override
  Future<void> deleteTemporaryFile(String path) async {
    final file = File(path);
    if (await file.exists()) await file.delete();
  }

  @override
  Future<void> playLocalAudio(String path) =>
      _audioPlayer.play(DeviceFileSource(path));

  @override
  Future<void> playAudioBytes(List<int> bytes) => _audioPlayer.play(
    BytesSource(Uint8List.fromList(bytes), mimeType: 'audio/mp4'),
  );

  @override
  Future<void> stopAudio() => _audioPlayer.stop();

  @override
  Future<void> dispose() async {
    await _audioRecorder.dispose();
    await _audioPlayer.dispose();
  }
}
