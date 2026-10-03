import 'package:flutter/foundation.dart';

import '../models/user_model.dart';
import '../services/secure_storage_service.dart';
import '../services/storage_service.dart';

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
    final hasDevelopmentSession = kDebugMode && currentUser != null;
    state =
        currentUser == null ||
            (accessToken?.isEmpty != false && !hasDevelopmentSession)
        ? SessionState.unauthenticated
        : SessionState.authenticated;
    notifyListeners();
  }

  Future<void> establishSession(UserModel user, String accessToken) async {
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
    currentUser = await _storageService.readCurrentUser();
    state = currentUser == null
        ? SessionState.unauthenticated
        : SessionState.authenticated;
    notifyListeners();
  }

  Future<void> applyContactSmsContent(
    String ownerUserId,
    String content,
    DateTime updatedAt,
  ) async {
    final user = currentUser;
    if (user == null || user.id != ownerUserId) return;
    currentUser = user.copyWith(
      contentTemplate: content,
      sosSettingsUpdatedAt: updatedAt,
    );
    await _storageService.writeCurrentUser(currentUser!);
    notifyListeners();
  }

  Future<void> signOut() async {
    await _secureStorageService.deleteAccessToken();
    await _storageService.clearCurrentUser();
    currentUser = null;
    state = SessionState.unauthenticated;
    notifyListeners();
  }
}
