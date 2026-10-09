import 'package:flutter/foundation.dart';

import '../data/repositories/profile_repository.dart';
import 'session_provider.dart';

class ProfileProvider extends ChangeNotifier {
  ProfileProvider(this._repository, this._sessionProvider);

  final ProfileRepository _repository;
  final SessionProvider _sessionProvider;

  bool _isLoading = false;
  bool get isLoading => _isLoading;

  String? _error;
  String? get error => _error;

  Future<void> fetchProfile() async {
    if (_sessionProvider.currentUser == null) return;

    _isLoading = true;
    _error = null;
    notifyListeners();

    try {
      final freshProfile = await _repository.getProfile();

      // Update session provider's user with fresh data
      // Preserve local-only settings like contentTemplate, countdownSeconds
      final updatedUser = _sessionProvider.currentUser!.copyWith(
        fullName: freshProfile.fullName,
        email: freshProfile.email,
        phoneNumber: freshProfile.phoneNumber,
        avatarUrl: freshProfile.avatarUrl,
        credibilityScore: freshProfile.credibilityScore,
        connectionCode: freshProfile.connectionCode,
        gender: freshProfile.gender,
        dateOfBirth: freshProfile.dateOfBirth,
        address: freshProfile.address,
        createdAt: freshProfile.createdAt,
      );

      await _sessionProvider.updateUserLocally(updatedUser);
    } catch (e) {
      _error = e.toString();
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  Future<void> updateProfile({
    required Map<String, String> data,
    String? avatarPath,
  }) async {
    if (_sessionProvider.currentUser == null) return;

    _isLoading = true;
    _error = null;
    notifyListeners();

    try {
      final updatedProfile = await _repository.updateProfile(
        data,
        avatarPath: avatarPath,
      );

      final updatedUser = _sessionProvider.currentUser!.copyWith(
        fullName: updatedProfile.fullName,
        email: updatedProfile.email,
        phoneNumber: updatedProfile.phoneNumber,
        avatarUrl: updatedProfile.avatarUrl,
        credibilityScore: updatedProfile.credibilityScore,
        connectionCode: updatedProfile.connectionCode,
        gender: updatedProfile.gender,
        dateOfBirth: updatedProfile.dateOfBirth,
        address: updatedProfile.address,
        createdAt: updatedProfile.createdAt,
      );

      await _sessionProvider.updateUserLocally(updatedUser);
    } catch (e) {
      _error = e.toString();
      throw e;
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }
}
