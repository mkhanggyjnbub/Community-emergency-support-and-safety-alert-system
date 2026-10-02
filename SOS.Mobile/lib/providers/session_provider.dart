import 'package:flutter/foundation.dart';

import '../models/user_model.dart';
import '../services/secure_storage_service.dart';
import '../services/storage_service.dart';
import '../utils/jwt_access_token.dart';

enum SessionState { initializing, authenticated, unauthenticated }

class SessionProvider extends ChangeNotifier {
  SessionProvider(this._storageService, this._secureStorageService);

  final StorageService _storageService;
  final SecureStorageService _secureStorageService;

  SessionState state = SessionState.initializing;
  UserModel? currentUser;

  Future<void> initialize() async {
    currentUser = await _storageService.readCurrentUser();
    final accessToken = await _secureStorageService.readAccessToken();
    final authenticatedUserId = accessToken == null
        ? null
        : JwtAccessToken.activeSubject(accessToken);
    final isValidSession =
        currentUser != null && authenticatedUserId == currentUser!.id;
    if (!isValidSession) {
      await _secureStorageService.deleteAccessToken();
      await _storageService.clearCurrentUser();
      currentUser = null;
    }
    state = isValidSession
        ? SessionState.authenticated
        : SessionState.unauthenticated;
    notifyListeners();
  }

  Future<void> establishSession(UserModel user, String accessToken) async {
    if (JwtAccessToken.activeSubject(accessToken) != user.id) {
      throw StateError('Access token does not belong to the signed-in user.');
    }
    await _storageService.writeCurrentUser(user);
    await _secureStorageService.writeAccessToken(accessToken);
    currentUser = user;
    state = SessionState.authenticated;
    notifyListeners();
  }

  Future<void> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
  }) async {
    await _storageService.updateCurrentUserSosSettings(
      message: message,
      autoRecordEvidence: autoRecordEvidence,
    );
    currentUser = await _storageService.readCurrentUser();
    notifyListeners();
  }

  Future<void> refreshProfile() async {
    await initialize();
  }

  Future<void> signOut() async {
    await _secureStorageService.deleteAccessToken();
    await _storageService.clearCurrentUser();
    currentUser = null;
    state = SessionState.unauthenticated;
    notifyListeners();
  }
}
