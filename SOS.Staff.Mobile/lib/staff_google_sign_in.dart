import 'package:flutter/foundation.dart';
import 'package:google_sign_in/google_sign_in.dart';

import 'staff_api.dart';

class StaffGoogleSignIn {
  static const serverClientId = String.fromEnvironment(
    'GOOGLE_SERVER_CLIENT_ID',
    defaultValue: '298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com',
  );
  static const _iosClientId = String.fromEnvironment('GOOGLE_IOS_CLIENT_ID');
  static Future<void>? _initialization;

  Future<String?> authenticate() async {
    if (kIsWeb ||
        ![
          TargetPlatform.android,
          TargetPlatform.iOS,
        ].contains(defaultTargetPlatform)) {
      throw const StaffApiError(
        'Google sign-in is available on Android and iOS.',
      );
    }
    if (serverClientId.isEmpty) {
      throw const StaffApiError(
        'The Google Web client ID has not been configured.',
      );
    }

    final google = GoogleSignIn.instance;
    try {
      final initialization = _initialization ??= google.initialize(
        serverClientId: serverClientId,
        clientId:
            defaultTargetPlatform == TargetPlatform.iOS &&
                _iosClientId.isNotEmpty
            ? _iosClientId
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
      if (error.code == GoogleSignInExceptionCode.canceled) return null;
      throw StaffApiError(switch (error.code) {
        GoogleSignInExceptionCode.clientConfigurationError => 'Check the OAuth configuration for this Staff app and its app signature.',
        GoogleSignInExceptionCode.providerConfigurationError =>
          'Google sign-in services are unavailable on this device.',
        _ => 'Could not complete Google sign-in. Try again.',
      });
    }
  }
}
