import '../../models/credibility_model.dart';
import '../remote/credibility_api_service.dart';

class CredibilityRepository {
  final CredibilityApiService _apiService;

  CredibilityRepository({CredibilityApiService? apiService})
      : _apiService = apiService ?? CredibilityApiService();

  Future<CredibilityModel> getCurrentCredibility(String token, {String? targetUserId}) async {
    return await _apiService.fetchCurrentCredibility(token, targetUserId: targetUserId);
  }

  Future<List<CredibilityHistoryModel>> getCredibilityHistory(
    String token, {
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async {
    return await _apiService.fetchCredibilityHistory(
      token,
      targetUserId: targetUserId,
      pageNumber: pageNumber,
      pageSize: pageSize,
      searchReason: searchReason,
    );
  }
}
