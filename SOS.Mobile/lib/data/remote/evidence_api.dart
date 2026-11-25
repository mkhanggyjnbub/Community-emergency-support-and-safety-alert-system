import '../../constants/api_constants.dart';
import '../../config/api_config.dart';
import '../../models/evidence_model.dart';
import 'api_client.dart';

class EvidenceApi {
  const EvidenceApi(this._client);

  final ApiClient _client;

  Future<EvidenceAccessStatus> getAccess(String userId) async =>
      EvidenceAccessStatus.fromJson(
        _map(
          await _client.get('${ApiConstants.evidence}/access?userId=$userId'),
        ),
      );

  Future<EvidenceAccessStatus> createPin(
    String userId,
    String pin,
    String confirmation,
  ) async => EvidenceAccessStatus.fromJson(
    _map(
      await _client.post(
        '${ApiConstants.evidence}/pin',
        body: {'userId': userId, 'pin': pin, 'confirmPin': confirmation},
      ),
    ),
  );

  Future<void> changePin(
    String userId,
    String currentPin,
    String newPin,
    String confirmation,
  ) async {
    await _client.put(
      '${ApiConstants.evidence}/pin',
      body: {
        'userId': userId,
        'currentPin': currentPin,
        'newPin': newPin,
        'confirmNewPin': confirmation,
      },
    );
  }

  Future<int> requestPinRecovery(String userId) async {
    final response = _map(
      await _client.post(
        '${ApiConstants.evidence}/pin/recovery/request',
        body: {'userId': userId},
      ),
    );
    return response['expiresInSeconds'] as int? ?? 60;
  }

  Future<String> verifyPinRecoveryOtp(String userId, String otp) async {
    final response = _map(
      await _client.post(
        '${ApiConstants.evidence}/pin/recovery/verify',
        body: {'userId': userId, 'otp': otp},
      ),
    );
    return response['recoveryToken']! as String;
  }

  Future<EvidenceAccessStatus> resetPin(
    String userId,
    String recoveryToken,
    String newPin,
    String confirmation,
  ) async => EvidenceAccessStatus.fromJson(
    _map(
      await _client.post(
        '${ApiConstants.evidence}/pin/recovery/reset',
        body: {
          'userId': userId,
          'recoveryToken': recoveryToken,
          'newPin': newPin,
          'confirmNewPin': confirmation,
        },
      ),
    ),
  );

  Future<void> setAccess(String userId, bool enabled, {String? pin}) async {
    await _client.put(
      '${ApiConstants.evidence}/access',
      body: {'userId': userId, 'isEnabled': enabled, 'pin': pin},
    );
  }

  Future<void> verifyPin(String userId, String pin) async {
    await _client.post(
      '${ApiConstants.evidence}/verify',
      body: {'userId': userId, 'pin': pin},
    );
  }

  Future<EvidenceUploadModel> uploadFile(
    String userId,
    String pin,
    String filePath,
  ) async => EvidenceUploadModel.fromJson(
    _map(
      await _client.uploadFile(
        '${ApiConstants.evidence}/upload',
        filePath: filePath,
        fields: {'userId': userId, 'pin': pin},
      ),
    ),
  );

  Future<List<int>> downloadFile(String fileUrl, String pin) {
    final baseUrl = ApiConfig.baseUrl;
    final path = fileUrl.startsWith(baseUrl)
        ? fileUrl.substring(baseUrl.length)
        : fileUrl;
    return _client.getBytes(path, headers: _pinHeader(pin));
  }

  Future<void> deleteUploadedFile(String userId, String pin, String fileUrl) {
    final fileName = Uri.parse(fileUrl).pathSegments.last;
    return _client.delete(
      '${ApiConstants.evidence}/file/${Uri.encodeComponent(fileName)}'
      '?userId=${Uri.encodeQueryComponent(userId)}',
      headers: _pinHeader(pin),
    );
  }

  Future<List<EvidenceModel>> getAll(String userId) async {
    final response = _data(
      await _client.get('${ApiConstants.evidence}?userId=$userId'),
    );
    return (response! as List)
        .map(
          (item) =>
              EvidenceModel.fromJson(Map<String, Object?>.from(item as Map)),
        )
        .toList();
  }

  Future<EvidenceDetailModel> getDetail(
    String userId,
    String groupId,
    String pin,
  ) async => EvidenceDetailModel.fromJson(
    _map(
      await _client.get(
        '${ApiConstants.evidence}/$groupId?userId=$userId',
        headers: _pinHeader(pin),
      ),
    ),
  );

  Future<EvidenceModel> create(Map<String, Object?> request) async =>
      EvidenceModel.fromJson(
        _map(
          await _client.post(
            ApiConstants.evidence,
            body: request,
            headers: _idempotencyHeader(request),
          ),
        ),
      );

  Future<EvidenceModel> update(
    String groupId,
    Map<String, Object?> request,
  ) async => EvidenceModel.fromJson(
    _map(
      await _client.put(
        '${ApiConstants.evidence}/$groupId',
        body: request,
        headers: _idempotencyHeader(request),
      ),
    ),
  );

  Future<void> delete(String userId, String groupId, String pin) =>
      _client.delete(
        '${ApiConstants.evidence}/$groupId?userId=$userId',
        headers: _pinHeader(pin),
      );

  static Map<String, String> _pinHeader(String pin) => {'X-Evidence-Pin': pin};

  static Map<String, String> _idempotencyHeader(Map<String, Object?> request) =>
      {'Idempotency-Key': request['clientRequestId']! as String};

  static Map<String, Object?> _map(Object? value) {
    value = _data(value);
    if (value is! Map) {
      throw const FormatException('Evidence API response must be an object.');
    }
    return Map<String, Object?>.from(value);
  }

  static Object? _data(Object? value) {
    if (value is Map && value.containsKey('success')) {
      return value['data'];
    }
    return value;
  }
}
