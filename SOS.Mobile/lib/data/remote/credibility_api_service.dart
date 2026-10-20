import '../../constants/api_constants.dart';
import '../../models/credibility_model.dart';
import 'api_client.dart';

class CredibilityApiService {
  const CredibilityApiService(this._client);

  final ApiClient _client;

  Future<CredibilityModel> fetchCurrentCredibility({
    String? targetUserId,
  }) async {
    final query = targetUserId == null || targetUserId.isEmpty
        ? ''
        : '?targetUserId=${Uri.encodeQueryComponent(targetUserId)}';
    final response = await _client.get(
      '${ApiConstants.credibility}/current$query',
    );
    return CredibilityModel.fromJson(_dataMap(response));
  }

  Future<List<CredibilityHistoryModel>> fetchCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async {
    final parameters = <String, String>{
      'pageNumber': '$pageNumber',
      'pageSize': '$pageSize',
      if (targetUserId != null && targetUserId.isNotEmpty)
        'targetUserId': targetUserId,
      if (searchReason != null && searchReason.isNotEmpty)
        'searchReason': searchReason,
    };
    final query = Uri(queryParameters: parameters).query;
    final response = await _client.get(
      '${ApiConstants.credibility}/history?$query',
    );
    final data = _dataMap(response);
    final items = data['items'] ?? data['Items'];
    if (items is! List) return const [];
    return items
        .whereType<Map<String, dynamic>>()
        .map(CredibilityHistoryModel.fromJson)
        .toList(growable: false);
  }

  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) async {
    final response = await _client.post(
      '${ApiConstants.credibility}/restore-requests',
      body: {
        'credibilityHistoryId': credibilityHistoryId,
        'requestContent': requestContent,
      },
    );
    return CredibilityRestoreRequestModel.fromJson(_dataMap(response));
  }

  Map<String, dynamic> _dataMap(Object? response) {
    if (response is! Map<String, dynamic>) {
      throw const FormatException('Invalid credibility response.');
    }
    final data = response['data'] ?? response['Data'];
    if (data is! Map<String, dynamic>) {
      throw const FormatException('Missing credibility response data.');
    }
    return data;
  }
}
