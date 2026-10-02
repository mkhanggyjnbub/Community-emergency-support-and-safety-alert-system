<<<<<<< HEAD
import 'package:flutter/foundation.dart';

import '../data/repositories/session_repository.dart';
import '../models/user_model.dart';

enum SessionState { initializing, authenticated, unauthenticated, error }

class SessionProvider extends ChangeNotifier {
  SessionProvider(this._repository);

  final SessionRepository _repository;
  bool _disposed = false;

  SessionState state = SessionState.initializing;
  UserModel? currentUser;
  String? errorMessage;

  Future<void> initialize() async {
    state = SessionState.initializing;
    errorMessage = null;
    _notify();
    try {
      final user = await _repository.readCurrentUser();
      final accessToken = await _repository.readAccessToken();
      if (_disposed) return;
      currentUser = user;
      final hasDevelopmentSession = kDebugMode && user != null;
      state =
          user == null ||
              (accessToken?.isEmpty != false && !hasDevelopmentSession)
          ? SessionState.unauthenticated
          : SessionState.authenticated;
    } catch (_) {
      if (_disposed) return;
      currentUser = null;
      state = SessionState.error;
      errorMessage = 'Unable to restore your session.';
    }
    _notify();
  }

  Future<void> establishSession(UserModel user, String accessToken) async {
    await _repository.establishSession(user, accessToken);
    if (_disposed) return;
    currentUser = user;
    state = SessionState.authenticated;
    errorMessage = null;
    _notify();
=======
import 'dart:convert';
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

    bool isExpired = false;
    if (accessToken != null && accessToken.isNotEmpty) {
      isExpired = _isTokenExpired(accessToken);
    }

    state = currentUser == null || (accessToken?.isEmpty != false) || isExpired
        ? SessionState.unauthenticated
        : SessionState.authenticated;
    notifyListeners();
  }

  Future<bool> attemptRefresh(dynamic authRepository) async {
    final refreshToken = await _secureStorageService.readRefreshToken();
    if (refreshToken == null || refreshToken.isEmpty) return false;

    try {
      final result = await authRepository.refreshToken(refreshToken);
      final token = result['token'] as String;
      final newRefreshToken = result['refreshToken'] as String?;

      final user = currentUser ?? await _storageService.readCurrentUser();
      if (user != null) {
        await establishSession(user, token, refreshToken: newRefreshToken);
        return true;
      }
    } catch (e) {
      // Refresh failed, clean up
      await signOut();
    }
    return false;
  }

  bool _isTokenExpired(String token) {
    try {
      final parts = token.split('.');
      if (parts.length != 3) return true;
      final payload = utf8.decode(
        base64Url.decode(base64Url.normalize(parts[1])),
      );
      final payloadMap = jsonDecode(payload);
      if (payloadMap is Map<String, dynamic> && payloadMap.containsKey('exp')) {
        final exp = payloadMap['exp'] as int;
        final expirationDate = DateTime.fromMillisecondsSinceEpoch(exp * 1000);
        return DateTime.now().isAfter(expirationDate);
      }
      return true;
    } catch (e) {
      return true;
    }
  }

  Future<void> establishSession(
    UserModel user,
    String accessToken, {
    String? refreshToken,
  }) async {
    await _storageService.writeCurrentUser(user);
    await _secureStorageService.writeAccessToken(accessToken);
    if (refreshToken != null) {
      await _secureStorageService.writeRefreshToken(refreshToken);
    }
    currentUser = user;
    state = SessionState.authenticated;
    notifyListeners();
>>>>>>> origin/develop
  }

  Future<void> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
  }) async {
<<<<<<< HEAD
    final updatedUser = await _repository.updateSosSettings(
      message: message,
      autoRecordEvidence: autoRecordEvidence,
    );
    if (_disposed) return;
    currentUser = updatedUser;
    _notify();
  }

  Future<void> refreshProfile() async {
    final user = await _repository.readCurrentUser();
    if (_disposed) return;
    currentUser = user;
    state = user == null
        ? SessionState.unauthenticated
        : SessionState.authenticated;
    _notify();
  }

  Future<void> signOut() async {
    await _repository.clearSession();
    if (_disposed) return;
    currentUser = null;
    state = SessionState.unauthenticated;
    errorMessage = null;
    _notify();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
=======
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
>>>>>>> origin/develop
  }
}
