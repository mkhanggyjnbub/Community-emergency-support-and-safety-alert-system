import 'dart:async';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/app_failure.dart';
import '../../models/login_result.dart';
import '../../models/user_model.dart';
import '../remote/api_client.dart';
import '../remote/auth_api.dart';
import 'auth_repository.dart';

class RemoteAuthRepository implements AuthRepository {
  const RemoteAuthRepository(this._api);

  final AuthApi _api;

  @override
  Future<LoginResult> login(String email, String password) async {
    try {
      final response = await _api.login({
        'username': email.trim(),
        'password': password,
        'loginType': 'USER',
      });
      return _parseLogin(response, email.trim());
    } on ApiException catch (error) {
      throw _mapApiError(error);
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'Kết nối đăng nhập đã hết thời gian. Vui lòng thử lại.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Không thể kết nối đến máy chủ.',
      );
    } on http.ClientException {
      throw const AppFailure(
        FailureKind.network,
        'Không thể kết nối đến máy chủ.',
      );
    }
  }

  LoginResult _parseLogin(Object? response, String fallbackEmail) {
    if (response is! Map) {
      throw const AppFailure(
        FailureKind.server,
        'Phản hồi đăng nhập không hợp lệ.',
      );
    }
    final root = Map<String, Object?>.from(response);
    if (root['success'] == false) {
      throw AppFailure(
        FailureKind.unauthorized,
        root['message'] as String? ?? 'Email hoặc mật khẩu không đúng.',
      );
    }
    if (root['data'] is! Map) {
      throw const AppFailure(
        FailureKind.server,
        'Phản hồi đăng nhập không có dữ liệu người dùng.',
      );
    }
    final data = Map<String, Object?>.from(root['data']! as Map);
    final token = data['token'];
    final userId = data['userId'];
    final fullName = data['fullName'];
    if (token is! String ||
        token.isEmpty ||
        userId is! String ||
        userId.isEmpty ||
        fullName is! String ||
        fullName.isEmpty) {
      throw const AppFailure(
        FailureKind.server,
        'Phản hồi đăng nhập thiếu thông tin bắt buộc.',
      );
    }

    final now = DateTime.now().toUtc();
    return LoginResult(
      accessToken: token,
      user: UserModel(
        id: userId,
        fullName: fullName,
        email: _string(data['email']) ?? fallbackEmail,
        phoneNumber: _string(data['phoneNumber']),
        avatarUrl: _string(data['avatarUrl']),
        userType: _string(data['role']) ?? 'Customer',
        credibilityScore: _integer(data['credibilityScore']),
        supporterStatus: _string(data['supporterStatus']),
        contentTemplate: _string(data['contentTemplate']) ?? '',
        countdownSeconds: _integer(data['countdownSeconds'], fallback: 5),
        autoRecordEvidence: data['autoRecordEvidence'] == true,
        notifyContacts: data['notifyContacts'] != false,
        shareLiveLocation: data['shareLiveLocation'] != false,
        sosSettingsUpdatedAt: _date(data['sosSettingsUpdatedAt']),
        updatedAt: _date(data['updatedAt']),
        cacheFetchedAt: now,
      ),
    );
  }

  AppFailure _mapApiError(ApiException error) {
    return switch (error.statusCode) {
      400 => const AppFailure(
        FailureKind.validation,
        'Thông tin đăng nhập không hợp lệ.',
        statusCode: 400,
      ),
      401 => const AppFailure(
        FailureKind.unauthorized,
        'Email hoặc mật khẩu không đúng.',
        statusCode: 401,
      ),
      403 => const AppFailure(
        FailureKind.unauthorized,
        'Tài khoản đã bị vô hiệu hóa.',
        statusCode: 403,
      ),
      >= 500 => AppFailure(
        FailureKind.server,
        'Máy chủ đang gặp sự cố. Vui lòng thử lại.',
        statusCode: error.statusCode,
      ),
      _ => AppFailure(
        FailureKind.server,
        'Đăng nhập không thành công.',
        statusCode: error.statusCode,
      ),
    };
  }

  static String? _string(Object? value) =>
      value is String && value.isNotEmpty ? value : null;

  static int _integer(Object? value, {int fallback = 0}) =>
      value is num ? value.toInt() : fallback;

  static DateTime? _date(Object? value) =>
      value is String ? DateTime.tryParse(value)?.toUtc() : null;
}
