import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/app_failure.dart';
import '../../models/login_result.dart';
import '../../models/password_status.dart';
import '../../services/google_sign_in_service.dart';
import '../../models/user_model.dart';
import '../remote/api_client.dart';
import '../remote/auth_api.dart';
import 'auth_repository.dart';

class RemoteAuthRepository implements AuthRepository, AuthSessionValidator {
  RemoteAuthRepository(
    this._api, {
    this.deviceInfoProvider,
    Future<String?> Function()? googleTokenProvider,
  }) : _googleTokenProvider =
           googleTokenProvider ?? GoogleSignInService().authenticate;

  @override
  Future<String> validateSession() async {
    String? owner;
    await _guardApi(() async {
      final data = _requireData(
        await _api.session(),
        'Session validation failed.',
      );
      if (data['loginType'] != 'USER' ||
          !['Customer', 'Supporter'].contains(data['role'])) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'You do not have permission to access this application.',
        );
      }
      owner = data['userId'] as String?;
      if (owner == null || owner!.isEmpty) {
        throw const FormatException('Session owner is missing.');
      }
    });
    return owner!;
  }

  final Future<String?> Function() _googleTokenProvider;

  final Map<String, String> _registrationChallenges = {};

  final Future<Map<String, Object?>> Function()? deviceInfoProvider;

  final AuthApi _api;

  @override
  Future<PasswordStatus> getPasswordStatus() async {
    try {
      final data = _requireData(
        await _api.passwordStatus(),
        'Could not load password status.',
      );
      if (data['hasPassword'] is! bool || data['isGoogleLinked'] is! bool) {
        throw const AppFailure(
          FailureKind.server,
          'Invalid password status response.',
        );
      }
      return PasswordStatus(
        hasPassword: data['hasPassword'] as bool,
        isGoogleLinked: data['isGoogleLinked'] as bool,
      );
    } on ApiException catch (error) {
      throw _mapApiError(error);
    }
  }

  @override
  Future<LoginResult?> loginWithGoogle([String? existingPassword]) async {
    final token = await _googleTokenProvider();
    if (token == null) return null;
    final deviceInfo = await deviceInfoProvider?.call() ?? <String, Object?>{};
    return _authenticate(
      () => _api.googleLogin({
        ...deviceInfo,
        'idToken': token,
        'loginType': 'USER',
        'existingPassword': existingPassword,
      }),
    );
  }

  @override
  Future<LoginResult> login(String email, String password) async {
    final deviceInfo = await deviceInfoProvider?.call() ?? <String, Object?>{};
    return _authenticate(
      () => _api.login({
        ...deviceInfo,
        'username': email.trim(),
        'password': password,
        'loginType': 'USER',
      }),
      fallbackEmail: email.trim(),
    );
  }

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
        'The sign-in request timed out. Please try again.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the server. Please try again.',
      );
    } on http.ClientException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the server. Please try again.',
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
      () async => _rememberRegistrationChallenge(
        await _api.register({
          'fullName': fullName.trim(),
          'phone': phone.trim(),
          'email': email.trim(),
          'password': password,
        }),
        email,
      ),
    );
  }

  @override
  Future<void> verifyOtp(String email, String otp) async {
    await _guardApi(
      () async => _ensureSuccess(
        await _api.verifyOtp({
          'email': email.trim(),
          'otp': otp,
          'challengeId': _registrationChallenges[email.trim().toLowerCase()],
        }),
        'OTP verification failed',
      ),
    );
  }

  @override
  Future<void> resendRegistrationOtp(String email) => _guardApi(
    () async => _rememberRegistrationChallenge(
      await _api.resendRegistrationOtp({
        'email': email.trim(),
        'challengeId': _registrationChallenges[email.trim().toLowerCase()],
      }),
      email,
    ),
  );

  /// Converts backend error envelopes (`message` / `errors`) into [AppFailure]
  /// so the UI shows the server's reason, not the raw transport text.
  void _rememberRegistrationChallenge(Object? response, String email) {
    final data = _requireData(response, 'Registration failed');
    final challenge = data['challengeId'];
    if (challenge is! String || challenge.isEmpty) {
      throw const AppFailure(
        FailureKind.server,
        'Registration challenge is missing.',
      );
    }
    _registrationChallenges[email.trim().toLowerCase()] = challenge;
  }

  Future<void> _guardApi(Future<void> Function() request) async {
    try {
      await request();
    } on ApiException catch (error) {
      throw AppFailure(
        switch (error.statusCode) {
          400 => FailureKind.validation,
          401 || 403 => FailureKind.unauthorized,
          409 => FailureKind.conflict,
          _ => FailureKind.server,
        },
        _errorMessage(error.message),
        statusCode: error.statusCode,
        retryAfterSeconds: error.retryAfterSeconds,
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'The request timed out. Please try again.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the server. Please try again.',
      );
    } on http.ClientException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the server. Please try again.',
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
    await _guardApi(
      () async => _ensureSuccess(
        await _api.forgotPassword({'email': email, 'loginType': 'USER'}),
        'Forgot password request failed',
      ),
    );
  }

  @override
  Future<String> verifyForgotPasswordOtp(String email, String otp) async {
    String? result;
    await _guardApi(() async {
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
      result = resetToken;
    });
    return result!;
  }

  @override
  Future<void> resetPassword(
    String email,
    String resetToken,
    String newPassword,
    String confirmPassword,
  ) async {
    await _guardApi(
      () async => _ensureSuccess(
        await _api.resetPassword({
          'email': email,
          'resetToken': resetToken,
          'newPassword': newPassword,
          'confirmPassword': confirmPassword,
          'loginType': 'USER',
        }),
        'Reset password failed',
      ),
    );
  }

  @override
  Future<void> changePassword(
    String currentPassword,
    String newPassword,
    String confirmPassword,
  ) async {
    await _guardApi(
      () async => _ensureSuccess(
        await _api.changePassword({
          'oldPassword': currentPassword,
          'newPassword': newPassword,
          'confirmPassword': confirmPassword,
        }),
        'Change password failed',
      ),
    );
  }

  LoginResult _parseLogin(Object? response, String fallbackEmail) {
    final data = _requireData(response, 'Login failed');
    final loginType = _string(data['loginType']);
    final role = _string(data['role']);
    if ((loginType != null && loginType != 'USER') ||
        (role != null && !['Customer', 'Supporter'].contains(role))) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'You do not have permission to access this application.',
        statusCode: 403,
      );
    }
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
        'Unable to complete sign-in because the server response is incomplete. Please try again.',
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
        isAvailableForSupport: data['isAvailableForSupport'] == true,
        contentTemplate: _string(data['contentTemplate']) ?? '',
        countdownSeconds: _integer(data['countdownSeconds'], fallback: 5),
        autoRecordEvidence: data['autoRecordEvidence'] == true,
        notifyContacts: data['notifyContacts'] == true,
        notifySafetyCircle: data['notifySafetyCircle'] == true,
        useContactSettings: data['useContactSettings'] != false,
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
        'Invalid login information.',
        statusCode: 400,
      ),
      401 => const AppFailure(
        FailureKind.unauthorized,
        'Invalid email or password.',
        statusCode: 401,
      ),
      403 => AppFailure(
        FailureKind.unauthorized,
        _errorMessage(error.message) ==
                'You do not have permission to access this application.'
            ? _errorMessage(error.message)
            : 'Your account has been disabled.',
        statusCode: 403,
      ),
      429 => AppFailure(
        FailureKind.server,
        'Too many attempts. Please wait before trying again.',
        statusCode: 429,
        retryAfterSeconds: error.retryAfterSeconds,
      ),
      >= 500 => AppFailure(
        FailureKind.server,
        'An unexpected error occurred. Please try again.',
        statusCode: error.statusCode,
      ),
      _ => AppFailure(
        FailureKind.server,
        'Unable to sign in. Please try again.',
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
