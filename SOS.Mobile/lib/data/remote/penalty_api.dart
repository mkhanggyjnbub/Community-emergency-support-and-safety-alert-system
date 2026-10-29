import '../../constants/api_constants.dart';
import '../../models/penalty_model.dart';
import 'api_client.dart';

class PenaltyApi {
  const PenaltyApi(this._client);

  final ApiClient _client;

  Future<PenaltyListModel> list({
    String? search,
    String? behaviorId,
    String? audience,
  }) async {
    final parameters = <String, String>{
      'isActive': 'true',
      'pageNumber': '1',
      'pageSize': '100',
      if (search != null && search.isNotEmpty) 'search': search,
      if (behaviorId != null && behaviorId.isNotEmpty) 'behaviorId': behaviorId,
      if (audience != null && audience.isNotEmpty) 'audience': audience,
    };
    final response = await _client.get(
      '${ApiConstants.penalties}?${Uri(queryParameters: parameters).query}',
    );
    if (response is! Map<String, dynamic>) {
      throw const FormatException('Invalid penalty response.');
    }
    final data = response['data'];
    if (data is! Map<String, dynamic>) {
      throw const FormatException('Missing penalty response data.');
    }
    return PenaltyListModel.fromJson(data);
  }
}
