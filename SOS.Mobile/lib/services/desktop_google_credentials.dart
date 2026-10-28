import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:path/path.dart' as path;

import '../config/google_auth_config.dart';
import '../models/app_failure.dart';

typedef DesktopGoogleCredentials = ({String clientId, String clientSecret});

/// Debug runs can read the Git-ignored project configuration without extra CLI
/// flags. Release builds use explicit compile-time configuration only.
Future<DesktopGoogleCredentials> resolveDesktopGoogleCredentials({
  String configuredClientId = GoogleAuthConfig.desktopClientId,
  String configuredClientSecret = GoogleAuthConfig.desktopClientSecret,
  bool allowLocalFile = kDebugMode,
  Directory? workingDirectory,
  File? executable,
}) async {
  if (configuredClientId.isNotEmpty && configuredClientSecret.isNotEmpty) {
    return (clientId: configuredClientId, clientSecret: configuredClientSecret);
  }
  if (allowLocalFile) {
    final visited = <String>{};
    // flutter run may use either the project directory or the runner directory.
    for (final start in [
      workingDirectory ?? Directory.current,
      (executable ?? File(Platform.resolvedExecutable)).parent,
    ]) {
      var directory = start.absolute;
      for (var level = 0; level < 8; level++) {
        if (visited.add(directory.path) &&
            await File(path.join(directory.path, 'pubspec.yaml')).exists()) {
          final file = File(
            path.join(directory.path, 'config', 'google_auth.local.json'),
          );
          if (await file.exists()) {
            try {
              final data = jsonDecode(await file.readAsString());
              final id = data is Map ? data['GOOGLE_DESKTOP_CLIENT_ID'] : null;
              final secret = data is Map
                  ? data['GOOGLE_DESKTOP_CLIENT_SECRET']
                  : null;
              if (id is! String ||
                  id.trim().isEmpty ||
                  secret is! String ||
                  secret.trim().isEmpty) {
                throw const FormatException();
              }
              return (clientId: id.trim(), clientSecret: secret.trim());
            } on FormatException {
              throw const AppFailure(
                FailureKind.validation,
                'The local Desktop Google configuration is incomplete or invalid. Import the Desktop OAuth JSON again.',
              );
            } on FileSystemException {
              throw const AppFailure(
                FailureKind.validation,
                'Could not read the local Desktop Google configuration. Check file access and try again.',
              );
            }
          }
        }
        final parent = directory.parent;
        if (parent.path == directory.path) break;
        directory = parent;
      }
    }
  }
  throw const AppFailure(
    FailureKind.validation,
    'Google sign-in for Windows is not configured. Import the Desktop OAuth JSON into config/google_auth.local.json. Release builds require --dart-define-from-file.',
  );
}
