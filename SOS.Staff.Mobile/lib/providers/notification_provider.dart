import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/notification_repository.dart';
import '../models/staff_api_error.dart';
import '../models/staff_notification.dart';
import '../services/notification_service.dart';
import '../services/signalr_service.dart';
import 'session_provider.dart';

class NotificationProvider extends ChangeNotifier {
  NotificationProvider(this._repository, this._session, this._push, this._hub) {
    _session.addListener(_syncSession);
    _syncSession();
  }

  final NotificationRepository _repository;
  final SessionProvider _session;
  final NotificationService _push;
  final SignalRService _hub;
  final openNotification = ValueNotifier<String?>(null);

  Future<void> _deliveryStop = Future<void>.value();
  int? _deliveryRevision;
  bool _disposed = false;
  bool _loading = false;
  bool _reloadRequested = false;
  String? _error;
  List<StaffNotification> _notifications = const [];

  bool get loading => _loading;
  String? get error => _error;
  List<StaffNotification> get notifications => _notifications;

  bool _isActive(int revision) =>
      !_disposed &&
      !_session.restoring &&
      !_session.signingOut &&
      _session.session != null &&
      _session.revision == revision;

  void _syncSession() {
    final revision = _session.revision;
    final previous = _deliveryRevision;
    if (previous == revision) return;
    if (previous != null) {
      _deliveryRevision = null;
      _deliveryStop = _deliveryStop.then((_) => _stopDelivery(signOut: true));
      _notifications = const [];
      _loading = false;
      _reloadRequested = false;
      _error = null;
      openNotification.value = null;
      notifyListeners();
    }
    if (!_isActive(revision)) return;
    _deliveryRevision = revision;
    unawaited(_startDelivery(revision));
  }

  Future<void> _startDelivery(int revision) async {
    await _deliveryStop;
    if (!_isActive(revision)) return;
    unawaited(
      _push.start(
        registerToken: (token) async {
          if (_isActive(revision)) {
            await _session.authorized(
              (session) =>
                  _repository.registerPushToken(session.accessToken, token),
            );
          }
        },
        onReceived: () {
          if (_isActive(revision)) unawaited(reload());
        },
        onOpen: (id) {
          if (_isActive(revision)) openNotification.value = id;
        },
      ),
    );
    onResume();
  }

  void onResume() {
    if (!_isActive(_session.revision)) return;
    unawaited(refreshInbox());
    unawaited(_push.refreshRegistration());
  }

  Future<void> refreshInbox() async {
    final revision = _session.revision;
    if (!_isActive(revision)) return;
    await _deliveryStop;
    if (!_isActive(revision)) return;
    await reload();
    if (!_isActive(revision)) return;
    unawaited(
      _hub.connect(
        accessToken: () async =>
            _isActive(revision) ? _session.session!.accessToken : '',
        onNotification: (id) {
          if (!_isActive(revision)) return;
          if (id != null) unawaited(_push.alert(id));
          unawaited(reload());
        },
        onReconnected: () {
          if (_isActive(revision)) unawaited(reload());
        },
      ),
    );
  }

  Future<void> reload() async {
    final revision = _session.revision;
    if (!_isActive(revision)) return;
    if (_loading) {
      _reloadRequested = true;
      return;
    }
    _loading = true;
    notifyListeners();
    do {
      _reloadRequested = false;
      try {
        final items = await _session.authorized(
          (session) => _repository.getNotifications(session.accessToken),
        );
        if (!_isActive(revision)) return;
        _notifications = items;
        _error = null;
      } catch (error) {
        if (!_isActive(revision)) return;
        _error = StaffApiError.messageFor(error);
      }
    } while (_reloadRequested);
    _loading = false;
    notifyListeners();
  }

  Future<StaffNotification> readNotification(String id) async {
    final revision = _session.revision;
    final detail = await _session.authorized(
      (session) => _repository.getDetail(session.accessToken, id),
    );
    if (!_isActive(revision)) {
      throw const StaffApiError('Sign in to view this notification.');
    }
    unawaited(reload());
    return detail;
  }

  Future<void> _stopDelivery({required bool signOut}) async {
    try {
      await Future.wait([_push.stop(signOut: signOut), _hub.stop()]);
    } catch (_) {
      debugPrint('Could not finish stopping Staff notification delivery.');
    }
  }

  @override
  void dispose() {
    _disposed = true;
    _session.removeListener(_syncSession);
    openNotification.dispose();
    if (_deliveryRevision != null) unawaited(_stopDelivery(signOut: false));
    super.dispose();
  }
}
