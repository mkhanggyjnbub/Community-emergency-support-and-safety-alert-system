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

  Future<Object?> getMapCreator(String type, String id) => _client.get(
    '${ApiConstants.profile}/map-creator/${Uri.encodeComponent(type)}/${Uri.encodeComponent(id)}',
    background: true,
  );

  Future<Object?> getProfile() =>
      _client.get(ApiConstants.profile, background: true);
  Future<Object?> getAddressOptions() =>
      _client.get('${ApiConstants.profile}/address-options', background: true);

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

  Future<Object?> updateSupportLocation({
    required double latitude,
    required double longitude,
    required DateTime capturedAt,
  }) => _client.put(
    '${ApiConstants.profile}/support-location',
    body: {
      'latitude': latitude,
      'longitude': longitude,
      'capturedAt': capturedAt.toUtc().toIso8601String(),
    },
  );
}
