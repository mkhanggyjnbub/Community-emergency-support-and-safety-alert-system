import '../../constants/api_constants.dart';
import '../../models/supporter_performance_model.dart';
import 'api_client.dart';

class SupporterPerformanceApi {
  const SupporterPerformanceApi(this._client);
  final ApiClient _client;

  Future<SupporterPerformanceModel> getPerformance() async {
    final response = await _client.get(ApiConstants.supporterPerformance);
    return SupporterPerformanceModel.fromJson(_data(response));
  }

  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) async {
    final response = await _client.get(
      '${ApiConstants.supporterPerformance}/history?pageNumber=$pageNumber&pageSize=$pageSize',
    );
    final data = _data(response);
    final rawItems = data['items'];
    final items = rawItems is List
        ? rawItems
              .whereType<Map<String, dynamic>>()
              .map(SupportPointHistoryModel.fromJson)
              .toList(growable: false)
        : const <SupportPointHistoryModel>[];
    final parsedTotalPages = (data['totalPages'] as num?)?.toInt() ?? 1;
    return SupportPointHistoryPageModel(
      items: items,
      pageNumber: (data['pageNumber'] as num?)?.toInt() ?? pageNumber,
      totalPages: parsedTotalPages < 1 ? 1 : parsedTotalPages,
      totalItems: (data['totalItems'] as num?)?.toInt() ?? items.length,
    );
  }

  Future<void> requestRestore(String historyId, String content) async {
    await _client.post(
      '${ApiConstants.supporterPerformance}/restore-requests',
      body: {'supportPointHistoryId': historyId, 'requestContent': content},
    );
  }

  Map<String, dynamic> _data(Object? response) {
    if (response is! Map<String, dynamic>) {
      throw const FormatException('Invalid response.');
    }
    final data = response['data'] ?? response['Data'];
    if (data is! Map<String, dynamic>) {
      throw const FormatException('Missing response data.');
    }
    return data;
  }
}
