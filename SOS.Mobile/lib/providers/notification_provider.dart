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
  }) : _realtime = realtime,
       _onRealtimeNotification = onRealtimeNotification;

  final NotificationRepository repository;
  final SignalRService? _realtime;
  final ValueChanged<NotificationModel>? _onRealtimeNotification;
  List<NotificationModel> notifications = const [];
  bool loading = false;
  bool busy = false;
  String? error;
  int _revision = 0;
  bool _realtimeHandlerAdded = false;

  Future<void> startRealtime() async {
    final realtime = _realtime;
    if (realtime == null) return;
    if (!_realtimeHandlerAdded) {
      realtime.onNotification(_receiveRealtimeNotification);
      _realtimeHandlerAdded = true;
    }
    await realtime.connect();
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
    notifications = [
      notification,
      ...notifications.where((item) => item.id != notification.id),
    ];
    notifyListeners();
    _onRealtimeNotification?.call(notification);
  }

  Future<void> load() async {
    if (loading) return;
    loading = true;
    final revision = _revision;
    error = null;
    notifyListeners();
    try {
      final loaded = await repository.getNotifications();
      if (revision == _revision) notifications = loaded;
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
      }
    }
  }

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

  void clearSession() {
    _revision++;
    notifications = const [];
    loading = false;
    busy = false;
    error = null;
    unawaited(_realtime?.disconnect());
    notifyListeners();
  }

  @override
  void dispose() {
    unawaited(_realtime?.disconnect());
    super.dispose();
  }
}
