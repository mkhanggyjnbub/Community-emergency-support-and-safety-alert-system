import 'package:flutter/foundation.dart';

abstract final class ApiConfig {
  static const _configuredBaseUrl = String.fromEnvironment(
    'API_BASE_URL',
  );
  static const _configuredSignalRHubUrl = String.fromEnvironment(
    'SIGNALR_HUB_URL',
  );

  static String get baseUrl {
    if (_configuredBaseUrl.isNotEmpty) return _configuredBaseUrl;
    return 'http://${_defaultHost}:5080/api';
  }

  static String get signalRHubUrl {
    if (_configuredSignalRHubUrl.isNotEmpty) {
      return _configuredSignalRHubUrl;
    }
    return 'http://${_defaultHost}:5080/hubs/safety-alerts';
  }

  static String get _defaultHost =>
      !kIsWeb && defaultTargetPlatform == TargetPlatform.android
      ? '10.0.2.2'
      : 'localhost';

  static const timeout = Duration(seconds: 15);
}
