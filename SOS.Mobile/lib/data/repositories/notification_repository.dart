import '../../models/notification_model.dart';
import '../remote/notification_api.dart';
import 'remote_failure.dart';

abstract interface class NotificationRepository {
  Future<List<NotificationModel>> getNotifications();
  Future<NotificationDetail> getDetail(String id);
  Future<void> deleteNotification(String id);
}

class RemoteNotificationRepository implements NotificationRepository {
  const RemoteNotificationRepository(this._api);
  final NotificationApi _api;

  @override
  Future<List<NotificationModel>> getNotifications() async =>
      guardRemoteRequest(
        () async => (await _api.getAll() as List)
            .map(
              (item) => NotificationModel.fromJson(
                Map<String, dynamic>.from(item as Map),
              ),
            )
            .toList(),
      );

  @override
  Future<NotificationDetail> getDetail(String id) async => guardRemoteRequest(
    () async => NotificationDetail.fromJson(
      Map<String, dynamic>.from(await _api.getDetail(id) as Map),
    ),
  );

  @override
  Future<void> deleteNotification(String id) async =>
      guardRemoteRequest(() => _api.delete(id));
}
