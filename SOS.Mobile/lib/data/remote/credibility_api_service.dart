import 'dart:convert';
import 'package:http/http.dart' as http;
import '../../config/api_config.dart';
import '../../models/credibility_model.dart';

class CredibilityApiService {
  final http.Client client;

  CredibilityApiService({http.Client? client})
      : client = client ?? http.Client();

  Future<CredibilityModel> fetchCurrentCredibility(String token, {String? targetUserId}) async {
    Uri uri = Uri.parse('${ApiConfig.baseUrl}/credibility/current');
    if (targetUserId != null && targetUserId.isNotEmpty) {
      uri = uri.replace(queryParameters: {'targetUserId': targetUserId});
    }

    final headers = <String, String>{
      'Content-Type': 'application/json',
    };
    if (token.isNotEmpty) {
      headers['Authorization'] = 'Bearer $token';
    }

    final response = await client
        .get(uri, headers: headers)
        .timeout(ApiConfig.timeout);

    if (response.statusCode == 200) {
      final body = json.decode(response.body);
      final data = body['data'] ?? body['Data'];
      return CredibilityModel.fromJson(data);
    } else {
      final body = json.decode(response.body);
      final message = body['message'] ?? body['Message'] ?? 'Failed to load credibility score.';
      throw Exception(message);
    }
  }

  Future<List<CredibilityHistoryModel>> fetchCredibilityHistory(
    String token, {
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) async {
    final queryParams = <String, String>{
      'pageNumber': pageNumber.toString(),
      'pageSize': pageSize.toString(),
    };
    if (targetUserId != null && targetUserId.isNotEmpty) {
      queryParams['targetUserId'] = targetUserId;
    }
    if (searchReason != null && searchReason.isNotEmpty) {
      queryParams['searchReason'] = searchReason;
    }

    final uri = Uri.parse('${ApiConfig.baseUrl}/credibility/history').replace(queryParameters: queryParams);

    final headers = <String, String>{
      'Content-Type': 'application/json',
    };
    if (token.isNotEmpty) {
      headers['Authorization'] = 'Bearer $token';
    }

    final response = await client
        .get(uri, headers: headers)
        .timeout(ApiConfig.timeout);

    if (response.statusCode == 200) {
      final body = json.decode(response.body);
      final data = body['data'] ?? body['Data'];
      final rawItems = data['items'] ?? data['Items'] ?? [];
      if (rawItems is List) {
        return rawItems.map((h) => CredibilityHistoryModel.fromJson(h)).toList();
      }
      return [];
    } else {
      final body = json.decode(response.body);
      final message = body['message'] ?? body['Message'] ?? 'Failed to load credibility history.';
      throw Exception(message);
    }
  }
}
