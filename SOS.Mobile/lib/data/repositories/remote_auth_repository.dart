import 'dart:async';
import 'dart:convert';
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
  Future<LoginResult> login(String email, String password) => _authenticate(
    () => _api.login({
      'username': email.trim(),
      'password': password,
      'loginType': 'USER',
    }),
    fallbackEmail: email.trim(),
  );

  @override
  Future<void> logout(String token) async {
    await _guardApi(
      () async => _ensureSuccess(
        await _api.logout({'token': token, 'loginType': 'USER'}),
        'Logout failed',
      ),
    );
  }

  @override
  Future<LoginResult> refreshToken(String refreshToken) =>
      _authenticate(() => _api.refreshToken({'refreshToken': refreshToken}));

  Future<LoginResult> _authenticate(
    Future<Object?> Function() request, {
    String fallbackEmail = '',
  }) async {
    try {
      return _parseLogin(await request(), fallbackEmail);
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

  @override
  Future<void> register(
    String fullName,
    String phone,
    String email,
    String password,
  ) async {
    await _guardApi(
      () async => _ensureSuccess(
        await _api.register({
          'fullName': fullName.trim(),
          'phone': phone.trim(),
          'email': email.trim(),
          'password': password,
        }),
        'Registration failed',
      ),
    );
  }

  @override
  Future<void> verifyOtp(String email, String otp) async {
    await _guardApi(
      () async => _ensureSuccess(
        await _api.verifyOtp({'email': email.trim(), 'otp': otp}),
        'OTP verification failed',
      ),
    );
  }

  /// Converts backend error envelopes (`message` / `errors`) into [AppFailure]
  /// so the UI shows the server's reason, not the raw transport text.
  Future<void> _guardApi(Future<void> Function() request) async {
    try {
      await request();
    } on ApiException catch (error) {
      throw AppFailure(
        switch (error.statusCode) {
          400 => FailureKind.validation,
          409 => FailureKind.conflict,
          _ => FailureKind.server,
        },
        _errorMessage(error.message),
        statusCode: error.statusCode,
      );
    }
  }

  static String _errorMessage(String body) {
    try {
      final decoded = jsonDecode(body);
      if (decoded is Map) {
        final errors = decoded['errors'];
        if (errors is List && errors.isNotEmpty && errors.first is String) {
          return errors.first as String;
        }
        final message = decoded['message'];
        if (message is String && message.isNotEmpty) return message;
      }
    } on FormatException {
      // Non-JSON error body; fall through to the generic message.
    }
    return 'Request failed. Please try again.';
  }

  @override
  Future<void> requestPasswordReset(String email) async {
    _ensureSuccess(
      await _api.forgotPassword({'email': email, 'loginType': 'USER'}),
      'Forgot password request failed',
    );
  }

  @override
  Future<String> verifyForgotPasswordOtp(String email, String otp) async {
    final data = _requireData(
      await _api.verifyForgotPasswordOtp({
        'email': email,
        'otp': otp,
        'loginType': 'USER',
      }),
      'OTP verification failed',
    );
    final resetToken = data['resetToken'];
    if (resetToken is! String || resetToken.isEmpty) {
      throw const FormatException('Reset token is missing.');
    }
    return resetToken;
  }

  @override
  Future<void> resetPassword(
    String email,
    String resetToken,
    String newPassword,
    String confirmPassword,
  ) async {
    _ensureSuccess(
      await _api.resetPassword({
        'email': email,
        'resetToken': resetToken,
        'newPassword': newPassword,
        'confirmPassword': confirmPassword,
        'loginType': 'USER',
      }),
      'Reset password failed',
    );
  }

  @override
  Future<void> changePassword(
    String currentPassword,
    String newPassword,
    String confirmPassword,
  ) async {
    _ensureSuccess(
      await _api.changePassword({
        'oldPassword': currentPassword,
        'newPassword': newPassword,
        'confirmPassword': confirmPassword,
      }),
      'Change password failed',
    );
  }

  LoginResult _parseLogin(Object? response, String fallbackEmail) {
    final data = _requireData(response, 'Login failed');
    final token = data['token'];
    final refreshToken = data['refreshToken'];
    final userId = data['userId'];
    final fullName = data['fullName'];
    if (token is! String ||
        token.isEmpty ||
        refreshToken is! String ||
        refreshToken.isEmpty ||
        userId is! String ||
        userId.isEmpty ||
        fullName is! String ||
        fullName.isEmpty) {
      throw const AppFailure(
        FailureKind.server,
        'Phản hồi đăng nhập thiếu thông tin bắt buộc.',
      );
    }

    return LoginResult(
      accessToken: token,
      refreshToken: refreshToken,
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
        cacheFetchedAt: DateTime.now().toUtc(),
      ),
    );
  }

  Map<String, Object?> _requireData(Object? response, String fallbackMessage) {
    if (response is! Map) throw FormatException(fallbackMessage);
    final root = Map<String, Object?>.from(response);
    if (root['success'] != true || root['data'] is! Map) {
      throw Exception(_string(root['message']) ?? fallbackMessage);
    }
    return Map<String, Object?>.from(root['data']! as Map);
  }

  void _ensureSuccess(Object? response, String fallbackMessage) {
    if (response is! Map) throw FormatException(fallbackMessage);
    final root = Map<String, Object?>.from(response);
    if (root['success'] != true) {
      throw Exception(_string(root['message']) ?? fallbackMessage);
    }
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
