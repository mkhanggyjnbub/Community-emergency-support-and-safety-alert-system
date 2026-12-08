import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as path;
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/services/desktop_google_credentials.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "debug run reads local credentials without dart defines": "[UT505-01] DesktopGoogleCredentialsResolution_DebugRunReadsLocalCredentialsWithoutDartDefines_DebugRunReadsLocalCredentialsWithoutDartDefines",
  "runner finds project config from build output ancestors": "[UT505-06] DesktopGoogleCredentialsResolution_RunnerFindsProjectConfigFromBuildOutputAncestors_RunnerFindsProjectConfigFromBuildOutputAncestors",
  "explicit compile-time credentials take precedence": "[UT505-02] DesktopGoogleCredentialsResolution_ExplicitCompileTimeCredentialsTakePrecedence_ExplicitCompileTimeCredentialsTakePrecedence",
  "release mode never reads project credentials": "[UT505-05] DesktopGoogleCredentialsResolution_ReleaseModeNeverReadsProjectCredentials_ReleaseModeNeverReadsProjectCredentials",
  "invalid configuration produces a safe actionable error": "[UT505-03] DesktopGoogleCredentialsResolution_InvalidConfigurationProducesASafeActionableError_InvalidConfigurationProducesASafeActionableError",
  "missing local configuration fails without changing files": "[UT505-04] DesktopGoogleCredentialsResolution_MissingLocalConfigurationFailsWithoutChangingFiles_MissingLocalConfigurationFailsWithoutChangingFiles"
};


void main() {
  late Directory project;
  late File config;
  setUp(() async {
    project = await Directory.systemTemp.createTemp('sos-google-config-test-');
    await File(
      path.join(project.path, 'pubspec.yaml'),
    ).writeAsString('name: test');
    config = File(path.join(project.path, 'config', 'google_auth.local.json'));
    await config.parent.create();
    await config.writeAsString(
      jsonEncode({
        'GOOGLE_DESKTOP_CLIENT_ID': 'local-client',
        'GOOGLE_DESKTOP_CLIENT_SECRET': 'local-test-secret',
      }),
    );
  });
  tearDown(() async {
    final target = await project.resolveSymbolicLinks();
    final temporaryRoot = await Directory.systemTemp.resolveSymbolicLinks();
    if (!path.isWithin(temporaryRoot, target) ||
        !path.basename(target).startsWith('sos-google-config-test-')) {
      throw StateError(
        'Refusing to remove a directory outside the test fixture.',
      );
    }
    await Directory(target).delete(recursive: true);
  });

  Future<DesktopGoogleCredentials> resolve({
    Directory? workingDirectory,
    File? executable,
    bool allowLocalFile = true,
    String secret = '',
  }) => resolveDesktopGoogleCredentials(
    configuredClientId: 'compiled-client',
    configuredClientSecret: secret,
    workingDirectory: workingDirectory ?? project,
    executable: executable ?? File(path.join(project.path, 'app.exe')),
    allowLocalFile: allowLocalFile,
  );

  test(reportCaseTitle('debug run reads local credentials without dart defines', reportTitles), () async {
    final result = await resolve();
    expect(result.clientId, 'local-client');
    expect(result.clientSecret, 'local-test-secret');
  });

  test(reportCaseTitle('runner finds project config from build output ancestors', reportTitles), () async {
    final runner = Directory(
      path.join(project.path, 'build/windows/x64/runner/Debug'),
    );
    await runner.create(recursive: true);
    final result = await resolve(
      workingDirectory: runner,
      executable: File(path.join(runner.path, 'app.exe')),
    );
    expect(result.clientId, 'local-client');
  });

  test(reportCaseTitle('explicit compile-time credentials take precedence', reportTitles), () async {
    await config.writeAsString('invalid json');
    final result = await resolve(secret: 'compiled-test-secret');
    expect(result.clientId, 'compiled-client');
    expect(result.clientSecret, 'compiled-test-secret');
  });

  test(reportCaseTitle('release mode never reads project credentials', reportTitles), () async {
    await expectLater(
      resolve(allowLocalFile: false),
      throwsA(isA<AppFailure>()),
    );
  });

  test(reportCaseTitle('invalid configuration produces a safe actionable error', reportTitles), () async {
    await config.writeAsString(
      '{"GOOGLE_DESKTOP_CLIENT_SECRET":"private-test-value"',
    );
    await expectLater(
      resolve(),
      throwsA(
        isA<AppFailure>().having(
          (error) => error.message,
          'safe error',
          allOf(
            contains('incomplete or invalid'),
            isNot(contains('private-test-value')),
          ),
        ),
      ),
    );
  });

  test(reportCaseTitle('missing local configuration fails without changing files', reportTitles), () async {
    await config.delete();
    await expectLater(resolve(), throwsA(isA<AppFailure>()));
    expect(await config.exists(), false);
  });
}
