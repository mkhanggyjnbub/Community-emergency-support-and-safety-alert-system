import '../../constants/api_constants.dart';
import 'api_client.dart';

class ProfileApi {
  const ProfileApi(this._client);

  final ApiClient _client;

  Future<Object?> getProfile() => _client.get(ApiConstants.profile);
}
