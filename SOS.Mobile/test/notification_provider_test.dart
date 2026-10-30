import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test(
    'realtime notification updates the list and emits the parsed model',
    () async {
      final realtime = _FakeSignalRService();
      NotificationModel? received;
      final provider = NotificationProvider(
        _FakeNotificationRepository(),
        realtime: realtime,
        onRealtimeNotification: (notification) => received = notification,
      );
      addTearDown(provider.dispose);

      await provider.startRealtime();
      realtime.emitNotification({
        'notificationId': 'notification-1',
        'notificationType': 'safety_circle_member_joined',
        'title': 'You joined a Safety Circle',
        'summary': 'You joined Family Circle.',
        'createdAt': '2026-10-30T01:00:00Z',
        'isRead': false,
      });

      expect(realtime.connectCount, 1);
      expect(provider.notifications.single.id, 'notification-1');
      expect(received, same(provider.notifications.single));
      expect(received?.type, 'safety_circle_member_joined');
    },
  );
}

class _FakeSignalRService extends SignalRService {
  RealtimeHandler? _notificationHandler;
  int connectCount = 0;

  @override
  void onNotification(RealtimeHandler handler) {
    _notificationHandler = handler;
  }

  @override
  Future<void> connect() async {
    connectCount++;
  }

  @override
  Future<void> disconnect() async {}

  void emitNotification(Map<String, Object?> notification) {
    _notificationHandler?.call([notification]);
  }
}

class _FakeNotificationRepository implements NotificationRepository {
  @override
  Future<NotificationDetail> getDetail(String id) => throw UnimplementedError();

  @override
  Future<List<NotificationModel>> getNotifications() async => const [];
}
