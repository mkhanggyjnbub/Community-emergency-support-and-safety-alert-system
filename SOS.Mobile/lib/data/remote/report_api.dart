import 'api_client.dart';

class ReportApi {
  const ReportApi(this._client);
  final ApiClient _client;
  Future<Map<String, dynamic>> getAccess() async =>
      _data(await _client.get('/report/submission-access'));
  Future<Map<String, dynamic>> submit({
    required String targetType,
    required String targetId,
    required String behaviorId,
    required String reason,
    String? photoPath,
    String? mime,
  }) async => _data(
    await _client.postMultipart(
      '/report/submit',
      fields: {
        'targetType': targetType,
        'targetId': targetId,
        'behaviorId': behaviorId,
        'reason': reason,
      },
      filePath: photoPath,
      fileField: 'image',
      fileContentType: mime,
    ),
  );
  Map<String, dynamic> _data(Object? response) {
    if (response is! Map<String, dynamic> ||
        response['success'] != true ||
        response['data'] is! Map<String, dynamic>) {
      throw const FormatException('Invalid report response.');
    }
    return response['data'] as Map<String, dynamic>;
  }
}
