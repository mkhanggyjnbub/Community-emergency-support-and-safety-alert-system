import '../../constants/api_constants.dart';
import '../../models/violation_behavior_model.dart';
import 'api_client.dart';

class ViolationBehaviorApi {
  const ViolationBehaviorApi(this._client);

  final ApiClient _client;

  Future<ViolationBehaviorListModel> list({
    String? search,
    String? severity,
    String? audience,
  }) async {
    final parameters = <String, String>{
      'isActive': 'true',
      'pageNumber': '1',
      'pageSize': '100',
      if (search != null && search.isNotEmpty) 'search': search,
      if (severity != null && severity.isNotEmpty) 'severity': severity,
      if (audience != null && audience.isNotEmpty) 'audience': audience,
    };
    final response = await _client.get(
      '${ApiConstants.violationBehaviors}?${Uri(queryParameters: parameters).query}',
    );
    if (response is! Map<String, dynamic>) {
      throw const FormatException('Invalid violation behavior response.');
    }
    final data = response['data'];
    if (data is! Map<String, dynamic>) {
      throw const FormatException('Missing violation behavior response data.');
    }
    return ViolationBehaviorListModel.fromJson(data);
  }
}
