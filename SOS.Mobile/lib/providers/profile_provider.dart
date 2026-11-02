import 'package:flutter/foundation.dart';
import '../data/repositories/profile_repository.dart';
import '../models/user_model.dart';
import '../models/sos_user_profile.dart';
import '../models/app_failure.dart';
import '../models/province_address_option.dart';
import 'session_provider.dart';

class ProfileProvider extends ChangeNotifier {
  ProfileProvider(this._repository, this._sessionProvider) {
    _observedVersion = _sessionProvider.sessionVersion;
    _sessionProvider.addListener(_onSessionChanged);
  }
  final ProfileRepository _repository;
  Future<List<ProvinceAddressOption>>? _addressOptions;
  Future<List<ProvinceAddressOption>> getAddressOptions() async {
    final pending = _addressOptions ??= _repository.getAddressOptions();
    try {
      return await pending;
    } finally {
      if (identical(_addressOptions, pending)) _addressOptions = null;
    }
  }

  Future<SosUserProfile> getSosUser(
    String sosId,
    String? notificationId,
  ) async {
    final version = _sessionProvider.sessionVersion;
    final result = await _repository.getSosUser(sosId, notificationId);
    if (_disposed || version != _sessionProvider.sessionVersion) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Session changed. Please try again.',
      );
    }
    return result;
  }

  final SessionProvider _sessionProvider;
  bool _isLoading = false;
  bool _saving = false;
  Future<void>? _fetch;
  DateTime? _fetchedAt;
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
    _fetch = null;
    _fetchedAt = null;
    _saving = false;
    _isLoading = false;
    _error = null;
    _notify();
  }

  Future<void> fetchProfile({bool force = false}) {
    if (_fetch != null) return _fetch!;
    if (_saving ||
        !_sessionProvider.canUseRemoteServices ||
        (!force && ProfileCachePolicy.isFresh(_fetchedAt))) {
      return Future.value();
    }
    final pending = _run(() => _repository.getProfile(), false);
    _fetch = pending;
    return pending.whenComplete(() {
      if (identical(_fetch, pending)) _fetch = null;
    });
  }

  Future<void> updateProfile({
    required Map<String, String> data,
    String? avatarPath,
  }) =>
      _run(() => _repository.updateProfile(data, avatarPath: avatarPath), true);
  Future<void> _run(Future<UserModel> Function() action, bool propagate) async {
    final owner = _sessionProvider.currentUser?.id;
    if (_disposed || owner == null || _saving) {
      if (propagate) {
        throw StateError(
          'Profile is unavailable or another request is in progress.',
        );
      }
      return;
    }
    final version = _sessionProvider.sessionVersion;
    final request = ++_request;
    if (propagate) {
      _saving = true;
      _fetch = null;
    }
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
        profile.copyWith(
          contentTemplate: user.contentTemplate,
          countdownSeconds: user.countdownSeconds,
          autoRecordEvidence: user.autoRecordEvidence,
          notifyContacts: user.notifyContacts,
          notifySafetyCircle: user.notifySafetyCircle,
          useContactSettings: user.useContactSettings,
          sosSettingsUpdatedAt: user.sosSettingsUpdatedAt,
        ),
        expectedSessionVersion: version,
      );
      if (current()) _fetchedAt = DateTime.now();
      if (!current() && propagate) {
        throw StateError('Session changed. Please try again.');
      }
    } on BackgroundReadDeferred {
      if (propagate) rethrow;
      // SOS/session changes pause display refresh without discarding data.
    } catch (error) {
      if (current()) _error = error.toString();
      if (propagate) rethrow;
    } finally {
      if (current()) {
        _isLoading = false;
        _saving = false;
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
