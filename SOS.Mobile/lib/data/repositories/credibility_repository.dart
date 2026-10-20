import 'dart:async';
import 'dart:convert';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/credibility_model.dart';
import '../remote/api_client.dart';
import '../remote/credibility_api_service.dart';

abstract interface class CredibilityRepository {
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId});

  Future<List<CredibilityHistoryModel>> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  });

  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  });
}

class RemoteCredibilityRepository implements CredibilityRepository {
  const RemoteCredibilityRepository(this._apiService);

  final CredibilityApiService _apiService;

  @override
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) =>
      _guard(
        () => _apiService.fetchCurrentCredibility(targetUserId: targetUserId),
      );

  @override
  Future<List<CredibilityHistoryModel>> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) => _guard(
    () => _apiService.fetchCredibilityHistory(
      targetUserId: targetUserId,
      pageNumber: pageNumber,
      pageSize: pageSize,
      searchReason: searchReason,
    ),
  );

  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) => _guard(
    () => _apiService.createRestoreRequest(
      credibilityHistoryId: credibilityHistoryId,
      requestContent: requestContent,
    ),
  );

  Future<T> _guard<T>(Future<T> Function() request) async {
    try {
      return await request();
    } on ApiException catch (error) {
      throw AppFailure(
        _failureKind(error.statusCode),
        error.statusCode == 409
            ? _messageForStatus(error.statusCode)
            : _apiMessage(error) ?? _messageForStatus(error.statusCode),
        statusCode: error.statusCode,
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'Máy chủ phản hồi quá lâu. Vui lòng thử lại.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Không thể kết nối đến máy chủ. Hãy kiểm tra mạng của bạn.',
      );
    } on FormatException {
      throw const AppFailure(
        FailureKind.server,
        'Máy chủ trả về dữ liệu không hợp lệ.',
      );
    }
  }

  static FailureKind _failureKind(int statusCode) => switch (statusCode) {
    400 => FailureKind.validation,
    401 || 403 => FailureKind.unauthorized,
    404 => FailureKind.notFound,
    409 => FailureKind.conflict,
    >= 500 => FailureKind.server,
    _ => FailureKind.network,
  };

  static String _messageForStatus(int statusCode) => switch (statusCode) {
    400 => 'Thông tin yêu cầu khôi phục chưa hợp lệ.',
    401 => 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.',
    403 => 'Bạn không có quyền thực hiện thao tác này.',
    404 => 'Không tìm thấy lịch sử điểm cần khôi phục.',
    409 =>
      'Bạn đã gửi yêu cầu cho lần trừ điểm này và yêu cầu đang chờ xét duyệt.',
    >= 500 => 'Máy chủ đang gặp sự cố. Vui lòng thử lại sau.',
    _ => 'Không thể xử lý yêu cầu. Vui lòng thử lại.',
  };

  static String? _apiMessage(ApiException error) {
    try {
      final decoded = jsonDecode(error.message);
      if (decoded is Map<String, dynamic>) {
        final message = decoded['message'] ?? decoded['Message'];
        if (message is String && message.trim().isNotEmpty) {
          return message;
        }
      }
    } on FormatException {
      return null;
    }
    return null;
  }
}
