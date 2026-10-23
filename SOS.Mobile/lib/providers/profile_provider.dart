import 'package:flutter/foundation.dart';
import '../data/repositories/profile_repository.dart';
import '../models/user_model.dart';
import 'session_provider.dart';

class ProfileProvider extends ChangeNotifier {
  ProfileProvider(this._repository, this._sessionProvider) {
    _observedVersion = _sessionProvider.sessionVersion;
    _sessionProvider.addListener(_onSessionChanged);
  }
  final ProfileRepository _repository;
  final SessionProvider _sessionProvider;
  bool _isLoading = false;
  bool _disposed = false;
  int _request = 0;
  late int _observedVersion;
  String? _error;
  bool get isLoading => _isLoading;
  String? get error => _error;
  void _notify() {
    if (!_disposed) notifyListeners();
  }

  void _onSessionChanged() {
    if (_sessionProvider.sessionVersion == _observedVersion) return;
    _observedVersion = _sessionProvider.sessionVersion;
    _request++;
    _isLoading = false;
    _error = null;
    _notify();
  }

  Future<void> fetchProfile() => _run(() => _repository.getProfile(), false);
  Future<void> updateProfile({
    required Map<String, String> data,
    String? avatarPath,
  }) =>
      _run(() => _repository.updateProfile(data, avatarPath: avatarPath), true);
  Future<void> _run(Future<UserModel> Function() action, bool propagate) async {
    final owner = _sessionProvider.currentUser?.id;
    if (_disposed || owner == null || _isLoading) {
      if (propagate) {
        throw StateError(
          'Profile is unavailable or another request is in progress.',
        );
      }
      return;
    }
    final version = _sessionProvider.sessionVersion;
    final request = ++_request;
    bool current() =>
        !_disposed &&
        request == _request &&
        version == _sessionProvider.sessionVersion &&
        owner == _sessionProvider.currentUser?.id;
    _isLoading = true;
    _error = null;
    _notify();
    try {
      final profile = await action();
      if (!current()) {
        if (propagate) throw StateError('Session changed. Please try again.');
        return;
      }
      if (profile.id != owner) {
        throw StateError('Profile does not belong to the signed-in user.');
      }
      final user = _sessionProvider.currentUser!;
      await _sessionProvider.updateUserLocally(
        user.copyWith(
          fullName: profile.fullName,
          email: profile.email,
          phoneNumber: profile.phoneNumber,
          avatarUrl: profile.avatarUrl,
          userType: profile.userType,
          credibilityScore: profile.credibilityScore,
          supportPoints: profile.supportPoints,
          connectionCode: profile.connectionCode,
          gender: profile.gender,
          dateOfBirth: profile.dateOfBirth,
          address: profile.address,
          createdAt: profile.createdAt,
        ),
        expectedSessionVersion: version,
      );
      if (!current() && propagate) {
        throw StateError('Session changed. Please try again.');
      }
    } catch (error) {
      if (current()) _error = error.toString();
      if (propagate) rethrow;
    } finally {
      if (current()) {
        _isLoading = false;
        _notify();
      }
    }
  }

  @override
  void dispose() {
    _disposed = true;
    _request++;
    _sessionProvider.removeListener(_onSessionChanged);
    super.dispose();
  }
}
