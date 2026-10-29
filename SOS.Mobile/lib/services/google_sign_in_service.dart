import 'package:google_sign_in/google_sign_in.dart';
import 'package:flutter/foundation.dart';

import '../config/google_auth_config.dart';
import '../models/app_failure.dart';
import 'desktop_google_sign_in_service.dart';
import 'desktop_google_credentials.dart';

class GoogleSignInService {
  static const serverClientId = GoogleAuthConfig.serverClientId;
  static const clientId = GoogleAuthConfig.iosClientId;
  static Future<void>? _initialization;
  Future<String?>? _desktopAttempt;

  Future<String?> _authenticateDesktop() async {
    final credentials = await resolveDesktopGoogleCredentials();
    return DesktopGoogleSignInService(
      clientId: credentials.clientId,
      clientSecret: credentials.clientSecret,
    ).authenticate();
  }

  Future<String?> authenticate() async {
    if (!kIsWeb && defaultTargetPlatform == TargetPlatform.windows) {
      return _desktopAttempt ??= _authenticateDesktop().whenComplete(() {
        _desktopAttempt = null;
      });
    }
    if (serverClientId.isEmpty) {
      throw const AppFailure(
        FailureKind.validation,
        'Đăng nhập Google chưa được cấu hình.',
      );
    }
    try {
      await (_initialization ??= GoogleSignIn.instance.initialize(
        serverClientId: serverClientId,
        clientId: clientId.isEmpty ? null : clientId,
      ));
      if (!GoogleSignIn.instance.supportsAuthenticate()) {
        throw const AppFailure(
          FailureKind.validation,
          'Nền tảng này chưa hỗ trợ đăng nhập Google trong ứng dụng.',
        );
      }
      final account = await GoogleSignIn.instance.authenticate();
      final token = account.authentication.idToken;
      if (token == null || token.isEmpty) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Không nhận được xác thực Google.',
        );
      }
      return token;
    } on GoogleSignInException catch (error) {
      if (error.code == GoogleSignInExceptionCode.canceled) return null;
      throw const AppFailure(
        FailureKind.unauthorized,
        'Không thể đăng nhập Google. Vui lòng thử lại.',
      );
    }
  }
}
