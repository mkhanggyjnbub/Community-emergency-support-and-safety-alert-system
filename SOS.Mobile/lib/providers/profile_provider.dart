import 'package:flutter/foundation.dart';

import '../data/repositories/profile_repository.dart';
import '../models/user_model.dart';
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
}
