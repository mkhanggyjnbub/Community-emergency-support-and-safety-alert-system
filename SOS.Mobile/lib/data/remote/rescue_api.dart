import '../../constants/api_constants.dart';
import '../../models/rescue_model.dart';
import 'api_client.dart';

class RescueApi {
  const RescueApi(this._client);

  final ApiClient _client;

  Future<List<RescueModel>> getAll() async {
    final response = await _client.get(ApiConstants.rescues);
    if (response is! List) {
      throw const FormatException('Rescue API response must be a list.');
    }
    return response
        .map(
          (item) =>
              RescueModel.fromJson(Map<String, Object?>.from(item as Map)),
        )
        .toList(growable: false);
  }

  Future<RescueAcceptance> accept(String sosRequestId) async {
    final response = await _client.post(
      '${ApiConstants.rescues}/${Uri.encodeComponent(sosRequestId)}/accept',
    );
    if (response is! Map) {
      throw const FormatException('Rescue acceptance must be an object.');
    }
    return RescueAcceptance.fromJson(Map<String, Object?>.from(response));
  }

  Future<RescueDetail> getDetail(String rescueRequestId) async {
    final response = await _client.get(
      '${ApiConstants.rescues}/${Uri.encodeComponent(rescueRequestId)}',
    );
    if (response is! Map) {
      throw const FormatException('Rescue detail must be an object.');
    }
    return RescueDetail.fromJson(Map<String, Object?>.from(response));
  }

  Future<RescueCancellation> cancel(
    String rescueRequestId,
    String reason,
  ) async {
    final response = await _client.post(
      '${ApiConstants.rescues}/${Uri.encodeComponent(rescueRequestId)}/cancel',
      body: {'reason': reason},
    );
    if (response is! Map) {
      throw const FormatException('Rescue cancellation must be an object.');
    }
    return RescueCancellation.fromJson(Map<String, Object?>.from(response));
  }

  Future<AdditionalRescueRequestResult> createAdditionalRequest(
    String rescueRequestId,
    String reason,
    int requestedSupporterCount,
  ) async {
    final response = await _client.post(
      '${ApiConstants.rescues}/${Uri.encodeComponent(rescueRequestId)}/additional-support',
      body: {
        'reason': reason,
        'requestedSupporterCount': requestedSupporterCount,
      },
    );
    if (response is! Map) {
      throw const FormatException(
        'Additional rescue request must be an object.',
      );
    }
    return AdditionalRescueRequestResult.fromJson(
      Map<String, Object?>.from(response),
    );
  }

  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  }) async {
    final response = await _client.get(
      '${ApiConstants.rescues}/history?page=$page&pageSize=$pageSize',
    );
    if (response is! Map) {
      throw const FormatException('Rescue history must be an object.');
    }
    return RescueHistoryPage.fromJson(Map<String, Object?>.from(response));
  }

  Future<RescueCompletionSubmission> submitCompletion(
    String rescueRequestId,
    String imagePath,
  ) async {
    final response = await _client.postMultipart(
      '${ApiConstants.rescues}/${Uri.encodeComponent(rescueRequestId)}/completion',
      fields: const {},
      filePath: imagePath,
      fileField: 'image',
    );
    if (response is! Map) {
      throw const FormatException('Rescue completion must be an object.');
    }
    return RescueCompletionSubmission.fromJson(
      Map<String, Object?>.from(response),
    );
  }
}
