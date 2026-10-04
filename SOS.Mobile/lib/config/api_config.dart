import 'dart:io';

// abstract final class ApiConfig {
//   static const _baseUrlOverride = String.fromEnvironment('API_BASE_URL');
//   static const _hubUrlOverride = String.fromEnvironment('SIGNALR_HUB_URL');
//   static final _localHost = Platform.isAndroid ? '10.0.2.2' : 'localhost';
//   static final baseUrl = _baseUrlOverride.isNotEmpty
//       ? _baseUrlOverride
//       : 'http://$_localHost:5080/api';
//   static final signalRHubUrl = _hubUrlOverride.isNotEmpty
//       ? _hubUrlOverride
//       : 'http://$_localHost:5080/hubs/safety-alerts';
//   static const timeout = Duration(seconds: 15);
// }

abstract final class ApiConfig {
  static const baseUrl = 'http://192.168.1.23:5000/api';
  static const signalRHubUrl = 'http://192.168.1.23:5000/hubs/safety-alerts';

  static const timeout = Duration(seconds: 15);
}
