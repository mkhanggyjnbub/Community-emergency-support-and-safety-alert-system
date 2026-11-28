import 'package:flutter/foundation.dart';

abstract final class ApiConfig {
  static const _baseUrlOverride = String.fromEnvironment('API_BASE_URL');
  static const _hubUrlOverride = String.fromEnvironment('SIGNALR_HUB_URL');
  static const _lanHost = String.fromEnvironment('LAN_HOST');
  static const connection = String.fromEnvironment(
    'API_CONNECTION',
    defaultValue: 'auto',
  );

  static void validate() {
    validateValues(connection, _baseUrlOverride, _hubUrlOverride);
  }

  static void validateValues(String mode, String api, String hub) {
    if (!['auto', 'usb', 'lan', 'wan'].contains(mode)) {
      throw StateError('API_CONNECTION must be auto, usb, lan or wan.');
    }
    final wan =
        mode == 'wan' || api.startsWith('https:') || hub.startsWith('https:');
    if (!wan) return;
    for (final entry in {'API_BASE_URL': api, 'SIGNALR_HUB_URL': hub}.entries) {
      final uri = Uri.tryParse(entry.value);
      if (uri == null ||
          uri.scheme != 'https' ||
          !uri.hasAuthority ||
          uri.host.isEmpty ||
          uri.userInfo.isNotEmpty ||
          uri.hasQuery ||
          uri.hasFragment ||
          ['localhost', '127.0.0.1', '10.0.2.2', '::1'].contains(uri.host)) {
        throw StateError(
          '${entry.key} must be an explicit public HTTPS URL without credentials, query or fragment for WAN.',
        );
      }
    }
    if (Uri.parse(api).path != '/api' ||
        Uri.parse(hub).path != '/hubs/safety-alerts') {
      throw StateError('WAN URLs must end with /api and /hubs/safety-alerts.');
    }
  }

  static String get baseUrl {
    validate();
    return _baseUrlOverride.isNotEmpty
        ? _baseUrlOverride
        : 'http://$_host:5080/api';
  }

  static String get signalRHubUrl {
    validate();
    return _hubUrlOverride.isNotEmpty
        ? _hubUrlOverride
        : 'http://$_host:5080/hubs/safety-alerts';
  }

  static String get _host {
    if (_lanHost.isNotEmpty) return _lanHost;
    return !kIsWeb && defaultTargetPlatform == TargetPlatform.android
        ? (kDebugMode ? '127.0.0.1' : '10.0.2.2')
        : 'localhost';
  }

  static const timeout = Duration(seconds: 15);
}
