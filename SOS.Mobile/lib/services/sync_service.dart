import '../data/repositories/sos_repository.dart';

class SyncService {
  const SyncService(this._sosRepository);

  final SosRepository _sosRepository;

  Future<void> synchronizePendingData() async {
    await _sosRepository.synchronizePendingRequests();
  }
}
