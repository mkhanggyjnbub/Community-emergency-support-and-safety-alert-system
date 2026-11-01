import '../../constants/api_constants.dart';
import 'api_client.dart';

class ProfileApi {
  const ProfileApi(this._client);

  final ApiClient _client;
  Future<Object?> getSosUser(
    String sosId,
    String? notificationId,
  ) => _client.get(
    '${ApiConstants.profile}/sos/${Uri.encodeComponent(sosId)}${notificationId == null ? '' : '?notificationId=${Uri.encodeComponent(notificationId)}'}',
  );

  Future<Object?> getProfile() =>
      _client.get(ApiConstants.profile, background: true);

  Future<Object?> updateProfile(
    Map<String, String> data, {
    String? avatarPath,
  }) => _client.putMultipart(
    ApiConstants.profile,
    fields: data,
    filePath: avatarPath,
    fileField: 'avatar',
  );

  Future<Object?> updateSupportAvailability(bool isAvailable) => _client.put(
    '${ApiConstants.profile}/support-availability',
    body: {'isAvailableForSupport': isAvailable},
  );
}
