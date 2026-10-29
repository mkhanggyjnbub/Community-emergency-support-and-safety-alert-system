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
        'Google sign-in has not been configured.',
      );
    }
    try {
      final initialization = _initialization ??= GoogleSignIn.instance
          .initialize(
            serverClientId: serverClientId,
            clientId:
                defaultTargetPlatform == TargetPlatform.iOS &&
                    clientId.isNotEmpty
                ? clientId
                : null,
          );
      try {
        await initialization;
      } catch (_) {
        // Do not cache a failed SDK initialization for the app's whole lifetime.
        if (identical(_initialization, initialization)) _initialization = null;
        rethrow;
      }
      if (!GoogleSignIn.instance.supportsAuthenticate()) {
        throw const AppFailure(
          FailureKind.validation,
          'Google sign-in is not supported in the app on this platform.',
        );
      }
      final account = await GoogleSignIn.instance.authenticate();
      final token = account.authentication.idToken;
      if (token == null || token.isEmpty) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Google authentication was not received.',
        );
      }
      return token;
    } on GoogleSignInException catch (error) {
      if (error.code == GoogleSignInExceptionCode.canceled) return null;
      final message = switch (error.code) {
        GoogleSignInExceptionCode.clientConfigurationError =>
          'Google sign-in configuration does not match this app build. Check the Android OAuth configuration.',
        GoogleSignInExceptionCode.providerConfigurationError =>
          'Google sign-in services are unavailable. Check Google Play services and try again.',
        GoogleSignInExceptionCode.uiUnavailable =>
          'Could not open Google account selection. Return to the login screen and try again.',
        GoogleSignInExceptionCode.interrupted =>
          'Google sign-in was interrupted. Please try again.',
        _ => 'Google sign-in failed. Please try again.',
      };
      throw AppFailure(FailureKind.unauthorized, message);
    }
  }
}
