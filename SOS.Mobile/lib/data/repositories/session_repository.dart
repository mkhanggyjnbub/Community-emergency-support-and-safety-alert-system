import '../../models/user_model.dart';
import '../../services/secure_storage_service.dart';
import '../../services/storage_service.dart';

abstract interface class SessionRepository {
  Future<UserModel?> readCurrentUser();

  Future<String?> readAccessToken();

  Future<void> establishSession(UserModel user, String accessToken);

  Future<UserModel?> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
  });

  Future<void> clearSession();
}

class LocalSessionRepository implements SessionRepository {
  LocalSessionRepository({
    StorageService? storageService,
    SecureStorageService? secureStorageService,
  }) : _storageService = storageService ?? StorageService(),
       _secureStorageService = secureStorageService ?? SecureStorageService();

  final StorageService _storageService;
  final SecureStorageService _secureStorageService;

  @override
  Future<UserModel?> readCurrentUser() => _storageService.readCurrentUser();

  @override
  Future<String?> readAccessToken() => _secureStorageService.readAccessToken();

  @override
  Future<void> establishSession(UserModel user, String accessToken) async {
    await _storageService.writeCurrentUser(user);
    await _secureStorageService.writeAccessToken(accessToken);
  }

  @override
  Future<UserModel?> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
  }) async {
    await _storageService.updateCurrentUserSosSettings(
      message: message,
      autoRecordEvidence: autoRecordEvidence,
    );
    return _storageService.readCurrentUser();
  }

  @override
  Future<void> clearSession() async {
    await _secureStorageService.deleteAccessToken();
    await _storageService.clearCurrentUser();
  }
}
