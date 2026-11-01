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
    required bool notifyContacts,
    required bool notifySafetyCircle,
    required bool useContactSettings,
  });

  Future<void> clearSession();
}

abstract interface class RefreshTokenSessionRepository {
  Future<String?> readRefreshToken();

  Future<void> writeRefreshToken(String refreshToken);
}

abstract interface class MutableSessionRepository {
  Future<void> writeCurrentUser(UserModel user);
}

class LocalSessionRepository
    implements
        SessionRepository,
        RefreshTokenSessionRepository,
        MutableSessionRepository {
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
  Future<String?> readRefreshToken() =>
      _secureStorageService.readRefreshToken();

  @override
  Future<void> writeRefreshToken(String refreshToken) =>
      _secureStorageService.writeRefreshToken(refreshToken);

  @override
  Future<void> writeCurrentUser(UserModel user) =>
      _storageService.writeCurrentUser(user);

  @override
  Future<void> establishSession(UserModel user, String accessToken) async {
    await _storageService.writeCurrentUser(user);
    await _secureStorageService.writeAccessToken(accessToken);
  }

  @override
  Future<UserModel?> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
    required bool notifyContacts,
    required bool notifySafetyCircle,
    required bool useContactSettings,
  }) async {
    await _storageService.updateCurrentUserSosSettings(
      message: message,
      autoRecordEvidence: autoRecordEvidence,
      notifyContacts: notifyContacts,
      notifySafetyCircle: notifySafetyCircle,
      useContactSettings: useContactSettings,
    );
    return _storageService.readCurrentUser();
  }

  @override
  Future<void> clearSession() async {
    await _secureStorageService.deleteAccessToken();
    await _secureStorageService.deleteRefreshToken();
    await _storageService.clearCurrentUser();
  }
}
