import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/notification_repository.dart';
import '../models/app_failure.dart';
import '../models/notification_model.dart';
import '../services/signalr_service.dart';

class NotificationProvider extends ChangeNotifier {
  NotificationProvider(
    this.repository, {
    SignalRService? realtime,
    ValueChanged<NotificationModel>? onRealtimeNotification,
    ValueChanged<NotificationModel>? onSyncedNotification,
    Duration reconnectDelay = const Duration(seconds: 5),
    Duration syncInterval = const Duration(seconds: 15),
  }) : _realtime = realtime,
       _onRealtimeNotification = onRealtimeNotification,
       _onSyncedNotification = onSyncedNotification,
       _reconnectDelay = reconnectDelay,
       _syncInterval = syncInterval;

  final NotificationRepository repository;
  final SignalRService? _realtime;
  final ValueChanged<NotificationModel>? _onRealtimeNotification;
  final ValueChanged<NotificationModel>? _onSyncedNotification;
  final Duration _reconnectDelay;
  final Duration _syncInterval;
  List<NotificationModel> notifications = const [];
  bool loading = false;
  bool busy = false;
  final Set<String> deletingIds = <String>{};
  String? error;
  int _revision = 0;
  bool _realtimeHandlerAdded = false;
  bool _realtimeEnabled = false;
  Timer? _reconnectTimer;
  Timer? _syncTimer;
  bool _notificationBaselineLoaded = false;
  final Set<String> _knownNotificationIds = <String>{};

  Future<void> startRealtime() async {
    final realtime = _realtime;
    if (realtime == null) return;
    _realtimeEnabled = true;
    _syncTimer ??= Timer.periodic(_syncInterval, (_) => unawaited(load()));
    if (!_realtimeHandlerAdded) {
      realtime.onNotification(_receiveRealtimeNotification);
      realtime.onReconnected(() {
        if (_realtimeEnabled) unawaited(load());
      });
      realtime.onClosed(_scheduleRealtimeReconnect);
      _realtimeHandlerAdded = true;
    }
    try {
      await realtime.connect();
      _reconnectTimer?.cancel();
      _reconnectTimer = null;
    } catch (error) {
      debugPrint('Notification realtime connection is unavailable: $error');
      _scheduleRealtimeReconnect();
    }
  }

  void _scheduleRealtimeReconnect() {
    if (!_realtimeEnabled || _reconnectTimer?.isActive == true) return;
    _reconnectTimer = Timer(_reconnectDelay, () {
      _reconnectTimer = null;
      if (_realtimeEnabled) unawaited(startRealtime());
    });
  }

  void _receiveRealtimeNotification(List<Object?>? arguments) {
    if (arguments == null || arguments.isEmpty || arguments.first is! Map) {
      return;
    }
    final notification = NotificationModel.fromJson(
      Map<String, dynamic>.from(arguments.first! as Map),
    );
    receiveExternalNotification(notification);
  }

  void receiveExternalNotification(NotificationModel notification) {
    final firstDelivery = _knownNotificationIds.add(notification.id);
    notifications = [
      notification,
      ...notifications.where((item) => item.id != notification.id),
    ];
    notifyListeners();
    if (firstDelivery) _onRealtimeNotification?.call(notification);
  }

  Future<void> load() async {
    if (loading) return;
    loading = true;
    final revision = _revision;
    var newlyDiscovered = const <NotificationModel>[];
    error = null;
    notifyListeners();
    try {
      final loaded = await repository.getNotifications();
      if (revision == _revision) {
        if (_notificationBaselineLoaded) {
          newlyDiscovered = loaded
              .where(
                (item) =>
                    !_knownNotificationIds.contains(item.id) ||
                    _shouldSurfaceOnLoad(item),
              )
              .toList(growable: false);
        } else {
          // Pending decisions must still open when the user launches the app
          // after missing SignalR or a device push notification.
          newlyDiscovered = loaded
              .where(_shouldSurfaceOnLoad)
              .toList(growable: false);
        }
        _knownNotificationIds.addAll(loaded.map((item) => item.id));
        _notificationBaselineLoaded = true;
        notifications = loaded;
      }
    } catch (failure) {
      if (revision == _revision) {
        error = failure is AppFailure
            ? failure.message
            : 'Unable to load notifications. Please try again.';
      }
    } finally {
      if (revision == _revision) {
        loading = false;
        notifyListeners();
        for (final notification in newlyDiscovered) {
          (_onSyncedNotification ?? _onRealtimeNotification)?.call(
            notification,
          );
        }
      }
    }
  }

  static bool _shouldSurfaceOnLoad(NotificationModel item) =>
      const {
        'sos_completion_confirmation',
        'evidence_access_requested',
      }.contains(item.type) &&
      !item.isRead;

  Future<NotificationDetail> open(String id) async {
    if (busy) throw StateError('Notification is already opening.');
    busy = true;
    final revision = _revision;
    notifyListeners();
    try {
      final detail = await repository.getDetail(id);
      if (revision != _revision) throw StateError('Session changed.');
      notifications = notifications
          .map((item) => item.id == id ? item.markRead() : item)
          .toList();
      return detail;
    } finally {
      if (revision == _revision) {
        busy = false;
        notifyListeners();
      }
    }
  }

  Future<void> deleteNotification(String id) async {
    if (!deletingIds.add(id)) return;
    final revision = _revision;
    notifyListeners();
    try {
      await repository.deleteNotification(id);
      if (revision == _revision) {
        notifications = notifications.where((item) => item.id != id).toList();
      }
    } finally {
      if (revision == _revision) {
        deletingIds.remove(id);
        notifyListeners();
      }
    }
  }

  void clearSession() {
    _revision++;
    _realtimeEnabled = false;
    _reconnectTimer?.cancel();
    _reconnectTimer = null;
    _syncTimer?.cancel();
    _syncTimer = null;
    _notificationBaselineLoaded = false;
    _knownNotificationIds.clear();
    notifications = const [];
    loading = false;
    busy = false;
    deletingIds.clear();
    error = null;
    unawaited(_realtime?.disconnect());
    notifyListeners();
  }

  @override
  void dispose() {
    _realtimeEnabled = false;
    _reconnectTimer?.cancel();
    _syncTimer?.cancel();
    unawaited(_realtime?.disconnect());
    super.dispose();
  }
}
