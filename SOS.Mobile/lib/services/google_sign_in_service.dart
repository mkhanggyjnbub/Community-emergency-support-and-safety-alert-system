import 'package:google_sign_in/google_sign_in.dart';

import '../models/app_failure.dart';

class GoogleSignInService {
  static const serverClientId = String.fromEnvironment(
    'GOOGLE_SERVER_CLIENT_ID',
  );
  static const clientId = String.fromEnvironment('GOOGLE_IOS_CLIENT_ID');
  static Future<void>? _initialization;

  Future<String?> authenticate() async {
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
