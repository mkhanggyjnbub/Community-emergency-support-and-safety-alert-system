import 'dart:async';
import 'dart:convert';
import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:signalr_netcore/signalr_client.dart';

import 'staff_api.dart';
import 'staff_google_sign_in.dart';
import 'staff_push.dart';

class StaffWorkspace extends ChangeNotifier {
  StaffWorkspace({StaffApi? api, FlutterSecureStorage? storage})
    : _api = api ?? StaffApi(),
      _storage = storage ?? const FlutterSecureStorage();

  static const _sessionKey = 'staff_session';
  static const _installationKey = 'staff_installation';

  final StaffApi _api;
  final FlutterSecureStorage _storage;
  final _push = StaffPush();
  final _google = StaffGoogleSignIn();
  final openNotification = ValueNotifier<String?>(null);
  StaffSession? session;
  bool restoring = true;
  bool signingIn = false;
  bool signingOut = false;
  bool loading = false;
  String? loginError;
  String? inboxError;
  List<StaffNotification> notifications = const [];
  HubConnection? _hub;
  Future<StaffSession>? _refreshInProgress;
  Future<void> _sessionWrite = Future<void>.value();
  bool _reloadRequested = false;
  bool _disposed = false;
  int _revision = 0;

  Future<void> restore() async {
    try {
      final saved = await _storage.read(key: _sessionKey);
      if (_disposed || saved == null) return;
      session = StaffSession.fromJson(
        jsonDecode(saved) as Map<String, dynamic>,
      );
      await _authorized(_api.validateSession);
    } catch (error) {
      if (_disposed) return;
      session = null;
      if (error is StaffApiError) loginError = error.message;
    } finally {
      if (!_disposed) {
        restoring = false;
        notifyListeners();
        if (session != null) _startDelivery();
      }
    }
  }

  String get _platform => switch (defaultTargetPlatform) {
    TargetPlatform.android => 'android',
    TargetPlatform.iOS => 'ios',
    _ => 'web',
  };

  Future<void> signIn(String email, String password) => _signIn(() async {
    return _api.login(
      email: email,
      password: password,
      platform: _platform,
      deviceIdentifier: await _installationId(),
    );
  });

  Future<void> signInWithGoogle(String existingPassword) => _signIn(() async {
    final token = await _google.authenticate();
    if (token == null || _disposed) return null;
    return _api.loginWithGoogle(
      idToken: token,
      platform: _platform,
      deviceIdentifier: await _installationId(),
      existingPassword: existingPassword,
    );
  });

  Future<void> _signIn(Future<StaffSession?> Function() authenticate) async {
    if (signingIn || signingOut || _disposed) return;
    signingIn = true;
    loginError = null;
    notifyListeners();
    try {
      final result = await authenticate();
      if (_disposed || result == null) return;
      await _save(result);
      if (_disposed) return;
      _revision++;
      session = result;
      _startDelivery();
    } catch (error) {
      loginError = messageFor(error);
    } finally {
      signingIn = false;
      if (!_disposed) notifyListeners();
    }
  }

  Future<String> _installationId() async {
    final existing = await _storage.read(key: _installationKey);
    if (existing != null) return existing;
    final random = Random.secure();
    final id = List.generate(
      32,
      (_) => random.nextInt(256).toRadixString(16).padLeft(2, '0'),
    ).join();
    await _storage.write(key: _installationKey, value: id);
    return id;
  }

  Future<void> _save(StaffSession? value) {
    final write = _sessionWrite.then(
      (_) => value == null
          ? _storage.delete(key: _sessionKey)
          : _storage.write(key: _sessionKey, value: jsonEncode(value.toJson())),
    );
    _sessionWrite = write.then<void>((_) {}, onError: (Object _) {});
    return write;
  }

  Future<T> _authorized<T>(Future<T> Function(StaffSession) request) async {
    final current = session;
    final revision = _revision;
    if (current == null) throw const StaffApiError('Sign in to continue.', 401);
    try {
      return await request(current);
    } on StaffApiError catch (error) {
      if (error.status != 401) rethrow;
      if (_disposed || revision != _revision) rethrow;
      try {
        final updated = !identical(current, session)
            ? session!
            : await (_refreshInProgress ??= _refresh(current, revision));
        if (_disposed || revision != _revision) rethrow;
        return await request(updated);
      } on StaffApiError catch (error) {
        if (error.status == 401 && revision == _revision && !_disposed) {
          await _clearSession(error.message);
        }
        rethrow;
      }
    }
  }

  Future<StaffSession> _refresh(StaffSession current, int revision) async {
    try {
      final next = await _api.refresh(current);
      if (_disposed || revision != _revision) {
        throw const StaffApiError('Your session has changed.');
      }
      await _save(next);
      if (_disposed || revision != _revision) {
        throw const StaffApiError('Your session has changed.');
      }
      session = next;
      return next;
    } finally {
      if (revision == _revision) _refreshInProgress = null;
    }
  }

  void _startDelivery() {
    final revision = _revision;
    unawaited(
      _push.start(
        registerToken: (token) async {
          if (_revision == revision && session != null && !signingOut) {
            await _authorized(
              (session) => _api.registerPushToken(session, token),
            );
          }
        },
        onReceived: () {
          if (_revision == revision) unawaited(reload());
        },
        onOpen: (id) {
          if (_revision == revision && session != null) {
            openNotification.value = id;
          }
        },
      ),
    );
    onResume();
  }

  void onResume() {
    if (_disposed || session == null || signingOut || restoring) return;
    unawaited(refreshInbox());
    unawaited(_push.refreshRegistration());
  }

  Future<void> refreshInbox() async {
    await reload();
    if (!_disposed && session != null && !signingOut) {
      unawaited(_connect());
    }
  }

  Future<void> _connect() async {
    if (_hub != null) return;
    final revision = _revision;
    final hub = HubConnectionBuilder()
        .withUrl(
          _api.hubUrl,
          options: HttpConnectionOptions(
            accessTokenFactory: () async =>
                revision == _revision ? session?.accessToken ?? '' : '',
          ),
        )
        .withAutomaticReconnect()
        .build();
    _hub = hub;
    hub.on('NotificationReceived', (arguments) {
      if (_disposed || revision != _revision || signingOut) return;
      if (arguments?.firstOrNull case {'notificationId': final String id}) {
        unawaited(_push.alert(id));
      }
      unawaited(reload());
    });
    hub.onreconnected(({connectionId}) {
      if (revision == _revision && !_disposed) unawaited(reload());
    });
    hub.onclose(({error}) {
      if (identical(_hub, hub)) _hub = null;
    });
    try {
      await hub.start();
    } catch (_) {
      if (identical(_hub, hub)) _hub = null;
    }
  }

  Future<void> reload() async {
    if (_disposed || session == null || signingOut) return;
    if (loading) {
      _reloadRequested = true;
      return;
    }
    final revision = _revision;
    loading = true;
    notifyListeners();
    do {
      _reloadRequested = false;
      try {
        final items = await _authorized(_api.listNotifications);
        if (_disposed || revision != _revision) return;
        notifications = items;
        inboxError = null;
      } catch (error) {
        if (_disposed || revision != _revision) return;
        inboxError = messageFor(error);
      }
    } while (_reloadRequested && !signingOut);
    loading = false;
    notifyListeners();
  }

  Future<StaffNotification> readNotification(String id) async {
    final detail = await _authorized(
      (session) => _api.getNotification(session, id),
    );
    unawaited(reload());
    return detail;
  }

  Future<void> signOut() async {
    if (signingOut || session == null) return;
    signingOut = true;
    notifyListeners();
    try {
      await _authorized(_api.logout);
    } catch (_) {
      // Local sign-out also works when the server is unreachable.
    } finally {
      if (session != null) await _clearSession();
    }
  }

  Future<void> _clearSession([String? error]) async {
    signingOut = true;
    _revision++;
    _refreshInProgress = null;
    session = null;
    loginError = error;
    inboxError = null;
    notifications = const [];
    loading = false;
    openNotification.value = null;
    final hub = _hub;
    _hub = null;
    if (!_disposed) notifyListeners();
    try {
      await Future.wait([
        _save(null),
        _push.stop(signOut: true),
        if (hub != null) hub.stop(),
      ]);
    } catch (_) {
      debugPrint('Could not finish clearing the Staff session.');
    } finally {
      signingOut = false;
      if (!_disposed) notifyListeners();
    }
  }

  static String messageFor(Object error) => error is StaffApiError
      ? error.message
      : 'Could not complete the request. Try again.';

  @override
  void dispose() {
    _disposed = true;
    openNotification.dispose();
    _api.close();
    unawaited(_push.stop());
    unawaited(_hub?.stop());
    super.dispose();
  }
}
