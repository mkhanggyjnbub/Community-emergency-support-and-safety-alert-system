import '../../models/staff_notification.dart';
import '../remote/notification_api.dart';

class NotificationRepository {
  const NotificationRepository(this._api);

  final NotificationApi _api;

  Future<List<StaffNotification>> getNotifications(String accessToken) async =>
      (await _api.getAll(accessToken))
          .map(
            (item) => StaffNotification.fromJson(item as Map<String, dynamic>),
          )
          .toList();

  Future<StaffNotification> getDetail(String accessToken, String id) async =>
      StaffNotification.fromJson(await _api.getDetail(accessToken, id));

  Future<void> registerPushToken(String accessToken, String token) =>
      _api.registerPushToken(accessToken, token);
}
