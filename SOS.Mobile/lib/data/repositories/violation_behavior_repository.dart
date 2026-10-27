import 'dart:async';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/violation_behavior_model.dart';
import '../remote/api_client.dart';
import '../remote/violation_behavior_api.dart';

abstract interface class ViolationBehaviorRepository {
  Future<ViolationBehaviorListModel> list({String? search, String? severity});
}

class RemoteViolationBehaviorRepository implements ViolationBehaviorRepository {
  const RemoteViolationBehaviorRepository(this._api);

  final ViolationBehaviorApi _api;

  @override
  Future<ViolationBehaviorListModel> list({
    String? search,
    String? severity,
  }) async {
    try {
      return await _api.list(search: search, severity: severity);
    } on ApiException catch (error) {
      throw AppFailure(
        _kind(error.statusCode),
        _message(error.statusCode),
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
        'Máy chủ trả về dữ liệu quy định không hợp lệ.',
      );
    } on Exception {
      throw const AppFailure(
        FailureKind.network,
        'Không thể tải danh sách hành vi vi phạm.',
      );
    }
  }

  static FailureKind _kind(int statusCode) => switch (statusCode) {
    400 => FailureKind.validation,
    401 || 403 => FailureKind.unauthorized,
    404 => FailureKind.notFound,
    >= 500 => FailureKind.server,
    _ => FailureKind.network,
  };

  static String _message(int statusCode) => switch (statusCode) {
    400 => 'Bộ lọc hành vi vi phạm không hợp lệ.',
    401 => 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.',
    403 => 'Tài khoản của bạn không được phép xem nội dung này.',
    >= 500 => 'Máy chủ đang gặp sự cố. Vui lòng thử lại sau.',
    _ => 'Không thể tải danh sách hành vi vi phạm.',
  };
}
