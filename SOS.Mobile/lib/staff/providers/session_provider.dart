import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../data/repositories/session_repository.dart';
import '../models/staff_api_error.dart';
import '../models/staff_session.dart';

class SessionProvider extends ChangeNotifier {
  SessionProvider(this._repository, this._auth);

  final SessionRepository _repository;
  final AuthRepository _auth;
  StaffSession? _session;
  Future<StaffSession>? _refreshInProgress;
  bool _disposed = false;
  bool _restoring = true;
  bool _signingOut = false;
  String? _error;
  int _revision = 0;

  StaffSession? get session => _session;
  bool get restoring => _restoring;
  bool get signingOut => _signingOut;
  String? get error => _error;
  int get revision => _revision;

  Future<void> restore() async {
    try {
      final saved = await _repository.read();
      if (_disposed || saved == null) return;
      _session = saved;
      await authorized(_auth.validateSession);
    } catch (error) {
      if (_disposed) return;
      _session = null;
      if (error is StaffApiError) _error = error.message;
    } finally {
      if (!_disposed) {
        _restoring = false;
        notifyListeners();
      }
    }
  }

  Future<void> open(StaffSession session) async {
    if (_disposed) return;
    await _repository.save(session);
    if (_disposed) return;
    _revision++;
    _session = session;
    _error = null;
    notifyListeners();
  }

  void dismissError() {
    if (_error == null) return;
    _error = null;
    notifyListeners();
  }

  Future<T> authorized<T>(Future<T> Function(StaffSession) request) async {
    final current = _session;
    final revision = _revision;
    if (current == null) throw const StaffApiError('Sign in to continue.', 401);
    try {
      return await request(current);
    } on StaffApiError catch (error) {
      if (error.status != 401 || _disposed || revision != _revision) rethrow;
      try {
        final updated = !identical(current, _session)
            ? _session!
            : await (_refreshInProgress ??= _refresh(current, revision));
        if (_disposed || revision != _revision) rethrow;
        return await request(updated);
      } on StaffApiError catch (error) {
        if (error.status == 401 && revision == _revision && !_disposed) {
          await _clear(error.message);
        }
        rethrow;
      }
    }
  }

  Future<StaffSession> _refresh(StaffSession current, int revision) async {
    try {
      final next = await _auth.refresh(current);
      if (_disposed || revision != _revision) {
        throw const StaffApiError('Your session has changed.');
      }
      await _repository.save(next);
      if (_disposed || revision != _revision) {
        throw const StaffApiError('Your session has changed.');
      }
      _session = next;
      return next;
    } finally {
      if (revision == _revision) _refreshInProgress = null;
    }
  }

  Future<void> signOut() async {
    if (_signingOut || _session == null) return;
    final revision = _revision;
    _signingOut = true;
    notifyListeners();
    try {
      await authorized(_auth.logout);
    } catch (_) {
      // Local sign-out also works when the server is unreachable.
    } finally {
      if (!_disposed && revision == _revision) await _clear();
    }
  }

  Future<void> _clear([String? error]) async {
    _signingOut = true;
    _revision++;
    _refreshInProgress = null;
    _session = null;
    _error = error;
    notifyListeners();
    try {
      await _repository.save(null);
    } catch (_) {
      debugPrint('Could not finish clearing the Staff session.');
    } finally {
      _signingOut = false;
      if (!_disposed) notifyListeners();
    }
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }
}
