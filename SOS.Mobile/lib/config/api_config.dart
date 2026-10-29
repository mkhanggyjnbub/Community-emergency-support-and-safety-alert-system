import 'package:flutter/foundation.dart';

abstract final class ApiConfig {
  static const _baseUrlOverride = String.fromEnvironment('API_BASE_URL');
  static const _hubUrlOverride = String.fromEnvironment('SIGNALR_HUB_URL');
  static const _lanHost = String.fromEnvironment('LAN_HOST');

  static String get baseUrl =>
      _baseUrlOverride.isNotEmpty ? _baseUrlOverride : 'http://$_host:5080/api';

  static String get signalRHubUrl => _hubUrlOverride.isNotEmpty
      ? _hubUrlOverride
      : 'http://$_host:5080/hubs/safety-alerts';

  static String get _host {
    if (_lanHost.isNotEmpty) return _lanHost;
    return !kIsWeb && defaultTargetPlatform == TargetPlatform.android
        ? (kDebugMode ? '127.0.0.1' : '10.0.2.2')
        : 'localhost';
  }

  static const timeout = Duration(seconds: 15);
}
