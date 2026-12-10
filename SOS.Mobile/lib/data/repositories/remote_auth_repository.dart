import '../../models/pending_registration.dart';
import '../local/pending_registration_store.dart';
import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/app_failure.dart';
import '../../models/device_login_verification.dart';
import '../../models/login_result.dart';
import '../../models/password_status.dart';
import '../../services/google_sign_in_service.dart';
import '../../models/user_model.dart';
import '../remote/api_client.dart';
import '../remote/auth_api.dart';
import 'auth_repository.dart';

class RemoteAuthRepository
    implements
        AuthRepository,
        DeviceLoginRepository,
        AuthSessionValidator,
        RegistrationRecoveryRepository {
  RemoteAuthRepository(
    this._api, {
    this.deviceInfoProvider,
    PendingRegistrationStore? registrationStore,
    Future<String?> Function()? googleTokenProvider,
  }) : _registrationStore =
           registrationStore ?? const SecurePendingRegistrationStore(),
       _googleTokenProvider =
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

  final PendingRegistrationStore _registrationStore;
  PendingRegistration? _pendingRegistration;
  int _registrationVersion = 0;
  @override
  String? registrationRecoveryWarning;
  @override
  Future<PendingRegistration?> readPendingRegistration() async {
    if (_pendingRegistration case final pending?) {
      if (DateTime.now().toUtc().isAfter(
        pending.expiresAt.add(PendingRegistration.recoveryLifetime),
      )) {
        await discardPendingRegistration();
        return null;
      }
      return pending;
    }
    final version = _registrationVersion;
    try {
      final saved = await _registrationStore.read();
      if (version != _registrationVersion) return _pendingRegistration;
      if (saved != null &&
          DateTime.now().toUtc().isAfter(
            saved.expiresAt.add(PendingRegistration.recoveryLifetime),
          )) {
        await discardPendingRegistration();
        return null;
      }
      _pendingRegistration = saved ?? _pendingRegistration;
    } catch (_) {
      registrationRecoveryWarning =
          'Could not read saved verification progress. Keep the app open until verification is complete.';
    }
    return _pendingRegistration;
  }

  @override
  Future<void> discardPendingRegistration() async {
    _registrationVersion++;
    _pendingRegistration = null;
    await _registrationStore.clear();
    registrationRecoveryWarning = null;
  }

  Future<PendingRegistration> _challengeFor(String email) async {
    final pending = await readPendingRegistration();
    if (pending == null || pending.email != email.trim().toLowerCase()) {
      throw const AppFailure(
        FailureKind.validation,
        'This verification session is no longer available. Please register again.',
      );
    }
    return pending;
  }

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

  @override
  Future<void> sendDeviceLoginOtp(DeviceLoginVerification verification) =>
      _deviceLoginRequest(() async {
        await _api.sendDeviceLoginOtp(verification.proof());
      });

  @override
  Future<LoginResult?> completeDeviceLogin(
    DeviceLoginVerification verification, [
    String? otp,
  ]) => _deviceLoginRequest(() async {
    final response = await _api.completeDeviceLogin(verification.proof(otp));
    final data = _requireData(response, 'Could not verify sign-in.');
    return data['waiting'] == true ? null : _parseLogin(response, '');
  });

  @override
  Future<PendingDeviceLogin?> pendingDeviceLogin() =>
      _deviceLoginRequest(() async {
        final response = await _api.pendingDeviceLogin();
        if (response is Map &&
            response['success'] == true &&
            response['data'] == null) {
          return null;
        }
        final data = _requireData(
          response,
          'Could not load the sign-in request.',
        );
        return PendingDeviceLogin(
          data['id'] as String,
          data['deviceName'] as String,
        );
      });

  @override
  Future<void> decideDeviceLogin(String id, bool approved) =>
      _deviceLoginRequest(() async {
        await _api.decideDeviceLogin(id, approved);
      });

  Future<T> _deviceLoginRequest<T>(Future<T> Function() request) async {
    try {
      return await request();
    } on ApiException catch (error) {
      throw AppFailure(
        error.statusCode == 401
            ? FailureKind.unauthorized
            : FailureKind.validation,
        _errorMessage(error.message),
        statusCode: error.statusCode,
        retryAfterSeconds: error.retryAfterSeconds,
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'The sign-in request timed out. Please try again.',
      );
    } on IOException {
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

  Future<LoginResult> _authenticate(
    Future<Object?> Function() request, {
    String fallbackEmail = '',
  }) async {
    try {
      return _parseLogin(await request(), fallbackEmail);
    } on ApiException catch (error) {
      throw _mapApiError(error);
    } on TlsException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to establish a secure connection. Check the backend HTTPS certificate.',
      );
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
    await _guardApi(() async {
      final pending = await _challengeFor(email);
      _ensureSuccess(
        await _api.verifyOtp({
          'email': pending.email,
          'otp': otp,
          'challengeId': pending.challengeId,
        }),
        'OTP verification failed',
      );
      try {
        await discardPendingRegistration();
      } catch (_) {
        registrationRecoveryWarning =
            'Email verified, but saved verification progress could not be removed from this device.';
      }
    });
  }

  @override
  Future<void> resendRegistrationOtp(String email) => _guardApi(() async {
    final pending = await _challengeFor(email);
    await _rememberRegistrationChallenge(
      await _api.resendRegistrationOtp({
        'email': pending.email,
        'challengeId': pending.challengeId,
      }),
      pending.email,
    );
  });

  Future<void> _rememberRegistrationChallenge(
    Object? response,
    String email,
  ) async {
    final data = _requireData(response, 'Registration failed');
    final challenge = data['challengeId'];
    if (challenge is! String || challenge.isEmpty) {
      throw const AppFailure(
        FailureKind.server,
        'Registration challenge is missing.',
      );
    }
    final pending = PendingRegistration(
      email: email.trim().toLowerCase(),
      challengeId: challenge,
      expiresAt: DateTime.now().toUtc().add(PendingRegistration.otpLifetime),
    );
    _registrationVersion++;
    _pendingRegistration = pending;
    try {
      await _registrationStore.write(pending);
      registrationRecoveryWarning = null;
    } catch (_) {
      registrationRecoveryWarning =
          'Could not save verification progress on this device. Keep the app open until verification is complete.';
    }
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
    if (data['verificationToken'] case final String verificationToken) {
      throw DeviceLoginVerification(
        data['accountId'] as String,
        verificationToken,
      );
    }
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
      404 => const AppFailure(
        FailureKind.server,
        'The sign-in endpoint was not found (HTTP 404). Check that the latest app is installed and the backend is deployed.',
        statusCode: 404,
      ),
      >= 300 && < 400 => AppFailure(
        FailureKind.server,
        'The sign-in server returned a redirect (HTTP ${error.statusCode}). Please contact support.',
        statusCode: error.statusCode,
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
        'Unable to sign in (HTTP ${error.statusCode}). Please try again.',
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
