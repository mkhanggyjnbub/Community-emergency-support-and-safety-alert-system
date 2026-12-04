import 'package:flutter/foundation.dart';
import 'package:google_sign_in/google_sign_in.dart';

import '../../config/google_auth_config.dart';
import '../models/staff_api_error.dart';

class GoogleSignInService {
  static Future<void>? _initialization;

  Future<String> authenticate() async {
    if (kIsWeb ||
        ![
          TargetPlatform.android,
          TargetPlatform.iOS,
        ].contains(defaultTargetPlatform)) {
      throw const StaffApiError(
        'Google sign-in is available on Android and iOS.',
      );
    }
    if (GoogleAuthConfig.serverClientId.isEmpty) {
      throw const StaffApiError(
        'The Google Web client ID has not been configured.',
      );
    }

    final google = GoogleSignIn.instance;
    try {
      final initialization = _initialization ??= google.initialize(
        serverClientId: GoogleAuthConfig.serverClientId,
        clientId:
            defaultTargetPlatform == TargetPlatform.iOS &&
                GoogleAuthConfig.iosClientId.isNotEmpty
            ? GoogleAuthConfig.iosClientId
            : null,
      );
      try {
        await initialization;
      } catch (_) {
        if (identical(_initialization, initialization)) _initialization = null;
        rethrow;
      }

      final account = await google.authenticate();
      final token = account.authentication.idToken;
      if (token == null || token.isEmpty) {
        throw const StaffApiError('Google did not return a sign-in token.');
      }
      return token;
    } on GoogleSignInException catch (error) {
      if (kDebugMode) {
        debugPrint('Staff Google sign-in returned ${error.code.name}.');
      }
      throw StaffApiError(switch (error.code) {
        GoogleSignInExceptionCode.canceled
            when defaultTargetPlatform == TargetPlatform.android =>
          'Google sign-in did not complete. If you selected an account, check the Staff app package and SHA-1 in Google Cloud.',
        GoogleSignInExceptionCode.canceled => 'Google sign-in was canceled.',
        GoogleSignInExceptionCode.clientConfigurationError =>
          'Check the OAuth configuration for this Staff app and its app signature.',
        GoogleSignInExceptionCode.providerConfigurationError =>
          'Google sign-in services are unavailable on this device.',
        _ => 'Could not complete Google sign-in. Try again.',
      });
    }
  }
}
