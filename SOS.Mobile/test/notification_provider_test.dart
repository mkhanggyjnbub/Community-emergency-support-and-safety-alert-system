import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "realtime notification updates the list and emits the parsed model": "[UT471-02] StartRealtime_TheListAndEmitsTheParsedModel_UpdatesTheListAndEmitsTheParsedModel",
  "initial realtime connection failure is retried": "[UT471-01] StartRealtime_InitialRealtimeConnectionFailureIsRetried_InitialRealtimeConnectionFailureIsRetried",
  "REST fallback emits only notifications discovered after baseline": "[UT468-01] Load_RESTFallbackEmitsOnlyNotificationsDiscoveredAfterBaseline_RESTFallbackEmitsOnlyNotificationsDiscoveredAfterBaseline",
  "REST sync does not use the foreground presentation callback": "[UT469-02] Load_RESTSyncDoesNotUseTheForegroundPresentationCallback_RESTSyncDoesNotUseTheForegroundPresentationCallback",
  "REST fallback does not emit an item already received by SignalR": "[UT469-01] Load_RESTFallbackDoesNotEmitAnItemAlreadyReceivedBySignalR_RESTFallbackDoesNotEmitAnItemAlreadyReceivedBySignalR",
  "SignalR and FCM delivery of one ID triggers presentation once": "[UT470-01] ReceiveExternalNotification_SignalRAndFCMDeliveryOfOneIDTriggersPresentationOnce_SignalRAndFCMDeliveryOfOneIDTriggersPresentationOnce",
  "REST fallback retries an unread SOS completion confirmation": "[UT468-02] Load_RESTFallbackRetriesAnUnreadSOSCompletionConfirmation_RESTFallbackRetriesAnUnreadSOSCompletionConfirmation",
  "initial REST load surfaces an unread Evidence access request": "[UT468-03] Load_InitialRESTLoadSurfacesAnUnreadEvidenceAccessRequest_InitialRESTLoadSurfacesAnUnreadEvidenceAccessRequest",
  "delete removes the notification from provider state": "[UT467-01] DeleteNotification_DeleteRemovesTheNotificationFromProviderState_DeleteRemovesTheNotificationFromProviderState"
};


void main() {
  test(
    reportCaseTitle('realtime notification updates the list and emits the parsed model', reportTitles),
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

  test(reportCaseTitle('initial realtime connection failure is retried', reportTitles), () async {
    final realtime = _FakeSignalRService(failuresBeforeConnect: 1);
    final provider = NotificationProvider(
      _FakeNotificationRepository(),
      realtime: realtime,
      reconnectDelay: Duration.zero,
    );
    addTearDown(provider.dispose);

    await provider.startRealtime();
    await Future<void>.delayed(Duration.zero);
    await Future<void>.delayed(Duration.zero);

    expect(realtime.connectCount, 2);
  });

  test(
    reportCaseTitle('REST fallback emits only notifications discovered after baseline', reportTitles),
    () async {
      final repository = _FakeNotificationRepository();
      final received = <NotificationModel>[];
      final provider = NotificationProvider(
        repository,
        onRealtimeNotification: received.add,
      );
      addTearDown(provider.dispose);

      repository.notifications = [_notification('existing', 'emergency')];
      await provider.load();
      expect(received, isEmpty);

      repository.notifications = [
        _notification('scheduled', 'emergency'),
        ...repository.notifications,
      ];
      await provider.load();
      await provider.load();

      expect(received.map((item) => item.id), ['scheduled']);
    },
  );

  test(reportCaseTitle('REST sync does not use the foreground presentation callback', reportTitles), () async {
    final repository = _FakeNotificationRepository();
    final foreground = <String>[];
    final synced = <String>[];
    final provider = NotificationProvider(
      repository,
      onRealtimeNotification: (item) => foreground.add(item.id),
      onSyncedNotification: (item) => synced.add(item.id),
    );
    addTearDown(provider.dispose);

    await provider.load();
    repository.notifications = [_notification('screen-off', 'emergency')];
    await provider.load();
    expect(foreground, isEmpty);
    expect(synced, ['screen-off']);

    provider.receiveExternalNotification(
      _notification('screen-on', 'emergency'),
    );
    expect(foreground, ['screen-on']);
  });

  test(
    reportCaseTitle('REST fallback does not emit an item already received by SignalR', reportTitles),
    () async {
      final repository = _FakeNotificationRepository();
      final received = <NotificationModel>[];
      final provider = NotificationProvider(
        repository,
        onRealtimeNotification: received.add,
      );
      addTearDown(provider.dispose);

      await provider.load();
      final notification = _notification('scheduled', 'emergency');
      provider.receiveExternalNotification(notification);
      repository.notifications = [notification];
      await provider.load();

      expect(received.map((item) => item.id), ['scheduled']);
    },
  );

  test(reportCaseTitle('SignalR and FCM delivery of one ID triggers presentation once', reportTitles), () {
    final received = <NotificationModel>[];
    final provider = NotificationProvider(
      _FakeNotificationRepository(),
      onRealtimeNotification: received.add,
    );
    addTearDown(provider.dispose);
    final notification = _notification('same-id', 'sos_alert');

    provider.receiveExternalNotification(notification);
    provider.receiveExternalNotification(notification);

    expect(received, hasLength(1));
    expect(provider.notifications, hasLength(1));
  });

  test(reportCaseTitle('REST fallback retries an unread SOS completion confirmation', reportTitles), () async {
    final repository = _FakeNotificationRepository()
      ..notifications = [
        _notification('completion', 'sos_completion_confirmation'),
      ];
    final received = <NotificationModel>[];
    final provider = NotificationProvider(
      repository,
      onRealtimeNotification: received.add,
    );
    addTearDown(provider.dispose);

    await provider.load();
    await provider.load();

    expect(received.map((item) => item.id), ['completion', 'completion']);
  });

  test(
    reportCaseTitle('initial REST load surfaces an unread Evidence access request', reportTitles),
    () async {
      final repository = _FakeNotificationRepository()
        ..notifications = [
          _notification('evidence-request', 'evidence_access_requested'),
        ];
      final received = <NotificationModel>[];
      final provider = NotificationProvider(
        repository,
        onRealtimeNotification: received.add,
      );
      addTearDown(provider.dispose);

      await provider.load();

      expect(received.map((item) => item.id), ['evidence-request']);
    },
  );

  test(reportCaseTitle('delete removes the notification from provider state', reportTitles), () async {
    final repository = _FakeNotificationRepository()
      ..notifications = [_notification('delete-me', 'emergency')];
    final provider = NotificationProvider(repository);
    addTearDown(provider.dispose);
    await provider.load();

    await provider.deleteNotification('delete-me');

    expect(provider.notifications, isEmpty);
    expect(repository.deletedIds, ['delete-me']);
  });
}

NotificationModel _notification(String id, String type) => NotificationModel(
  id: id,
  title: 'Scheduled alert',
  summary: 'Emergency content',
  type: type,
  createdAt: DateTime.utc(2026, 11, 3, 5, 30),
  isRead: false,
  senderName: 'Dispatcher',
  senderRole: 'Dispatcher',
);

class _FakeSignalRService extends SignalRService {
  _FakeSignalRService({this.failuresBeforeConnect = 0});

  RealtimeHandler? _notificationHandler;
  int failuresBeforeConnect;
  int connectCount = 0;

  @override
  void onNotification(RealtimeHandler handler) {
    _notificationHandler = handler;
  }

  @override
  void onReconnected(void Function() handler) {}

  @override
  void onClosed(void Function() handler) {}

  @override
  Future<void> connect() async {
    connectCount++;
    if (failuresBeforeConnect > 0) {
      failuresBeforeConnect--;
      throw StateError('connection failed');
    }
  }

  @override
  Future<void> disconnect() async {}

  void emitNotification(Map<String, Object?> notification) {
    _notificationHandler?.call([notification]);
  }
}

class _FakeNotificationRepository implements NotificationRepository {
  List<NotificationModel> notifications = const [];
  final List<String> deletedIds = [];

  @override
  Future<NotificationDetail> getDetail(String id) => throw UnimplementedError();

  @override
  Future<List<NotificationModel>> getNotifications() async => notifications;

  @override
  Future<void> deleteNotification(String id) async {
    deletedIds.add(id);
    notifications = notifications.where((item) => item.id != id).toList();
  }
}
