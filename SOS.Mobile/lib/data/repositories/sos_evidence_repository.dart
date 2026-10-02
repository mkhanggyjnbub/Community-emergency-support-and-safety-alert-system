import '../../services/sos_evidence_recorder.dart';
import 'evidence_repository.dart';

abstract interface class SosEvidenceRepository {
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

class LocalSosEvidenceRepository implements SosEvidenceRepository {
  LocalSosEvidenceRepository(EvidenceRepository evidenceRepository)
    : _recorder = LocalSosEvidenceRecorder(evidenceRepository);

  final SosEvidenceRecorder _recorder;

  @override
  bool get isRecording => _recorder.isRecording;

  @override
  Future<bool> requestPermission() => _recorder.requestPermission();

  @override
  Future<bool> start() => _recorder.start();

  @override
  Future<void> stopAndSave({
    required String ownerUserId,
    required String sosRequestId,
  }) => _recorder.stopAndSave(
    ownerUserId: ownerUserId,
    sosRequestId: sosRequestId,
  );

  @override
  Future<void> cancel() => _recorder.cancel();

  @override
  Future<void> dispose() => _recorder.dispose();
}
