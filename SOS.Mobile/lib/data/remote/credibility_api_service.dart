import '../../constants/api_constants.dart';
import '../../models/credibility_model.dart';
import '../../models/penalty_appeal_model.dart';
import 'api_client.dart';

class CredibilityApiService {
  const CredibilityApiService(this._client);

  final ApiClient _client;

  Future<PenaltyAppealPageModel> fetchPenaltyAppeals(int page) async =>
      PenaltyAppealPageModel.fromJson(
        _dataMap(await _client.get('/penalty-appeals/mine?page=$page')),
      );

  Future<PenaltyAppealModel> fetchPenaltyAppeal(String id) async =>
      PenaltyAppealModel(
        _dataMap(
          await _client.get('/penalty-appeals/mine/${Uri.encodeComponent(id)}'),
        ),
      );

  Future<PenaltyAppealModel> submitPenaltyAppeal(
    String id,
    String reason,
  ) async => PenaltyAppealModel(
    _dataMap(
      await _client.post(
        '/penalty-appeals/mine/${Uri.encodeComponent(id)}',
        body: {'reason': reason},
      ),
    ),
  );

  Future<CredibilityAccessStatusModel> fetchAccessStatus({
    String? targetUserId,
  }) async {
    final path = targetUserId == null || targetUserId.isEmpty
        ? '${ApiConstants.credibility}/access'
        : '${ApiConstants.credibility}/users/${Uri.encodeComponent(targetUserId)}/access';
    final response = await _client.get(path);
    return CredibilityAccessStatusModel.fromJson(_dataMap(response));
  }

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

  Future<CredibilityHistoryPageModel> fetchCredibilityHistory({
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
    final histories = items is List
        ? items
              .whereType<Map<String, dynamic>>()
              .map(CredibilityHistoryModel.fromJson)
              .toList(growable: false)
        : const <CredibilityHistoryModel>[];
    final parsedTotalPages =
        ((data['totalPages'] ?? data['TotalPages']) as num?)?.toInt() ?? 1;
    return CredibilityHistoryPageModel(
      items: histories,
      pageNumber:
          ((data['pageNumber'] ?? data['PageNumber']) as num?)?.toInt() ??
          pageNumber,
      totalPages: parsedTotalPages < 1 ? 1 : parsedTotalPages,
      totalItems:
          ((data['totalItems'] ?? data['TotalItems']) as num?)?.toInt() ??
          histories.length,
    );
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

  Future<CredibilityCheckInModel> fetchCheckInStatus() async {
    final response = await _client.get('${ApiConstants.credibility}/check-in');
    return CredibilityCheckInModel.fromJson(_dataMap(response));
  }

  Future<CredibilityCheckInModel> checkIn() async {
    final response = await _client.post('${ApiConstants.credibility}/check-in');
    return CredibilityCheckInModel.fromJson(_dataMap(response));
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
