import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../models/app_failure.dart';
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
    state = currentUser != null && authenticatedUserId == currentUser!.id
        ? SessionState.authenticated
        : SessionState.unauthenticated;
    notifyListeners();
  }

  Future<bool> attemptRefresh(AuthRepository authRepository) async {
    final refreshToken = await _secureStorageService.readRefreshToken();
    if (refreshToken == null || refreshToken.isEmpty) return false;

    try {
      final result = await authRepository.refreshToken(refreshToken);
      await establishSession(
        result.user,
        result.accessToken,
        refreshToken: result.refreshToken,
      );
      return true;
    } on AppFailure catch (error) {
      if (error.kind == FailureKind.unauthorized ||
          error.kind == FailureKind.validation) {
        await signOut();
      }
      return false;
    } catch (_) {
      await signOut();
      return false;
    }
  }

  Future<void> establishSession(
    UserModel user,
    String accessToken, {
    String? refreshToken,
  }) async {
    if (JwtAccessToken.activeSubject(accessToken) != user.id) {
      throw StateError('Access token does not belong to the signed-in user.');
    }
    await _storageService.writeCurrentUser(user);
    await _secureStorageService.writeAccessToken(accessToken);
    if (refreshToken != null) {
      await _secureStorageService.writeRefreshToken(refreshToken);
    }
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

  Future<void> refreshProfile() => initialize();

  Future<void> updateUserLocally(UserModel updatedUser) async {
    await _storageService.writeCurrentUser(updatedUser);
    currentUser = updatedUser;
    notifyListeners();
  }

  Future<void> signOut() async {
    await _secureStorageService.deleteAccessToken();
    await _secureStorageService.deleteRefreshToken();
    await _storageService.clearCurrentUser();
    currentUser = null;
    state = SessionState.unauthenticated;
    notifyListeners();
  }
}
