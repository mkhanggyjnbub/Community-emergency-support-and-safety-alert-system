import 'package:flutter/foundation.dart';

import '../data/repositories/notification_repository.dart';
import '../models/notification_model.dart';

class NotificationProvider extends ChangeNotifier {
  NotificationProvider(this.repository);

  final NotificationRepository repository;
  List<NotificationModel> notifications = const [];
  bool loading = false;
  bool busy = false;
  String? error;
  int _revision = 0;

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
      if (revision == _revision) error = failure.toString();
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
    notifyListeners();
  }
}
