abstract final class ApiConfig {
  static const baseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'http://10.10.10.254:5000/api',
  );
  static const signalRHubUrl = String.fromEnvironment(
    'SIGNALR_HUB_URL',
    defaultValue: 'http://10.10.10.254:5000/hubs/safety-alerts',
  );
  static const timeout = Duration(seconds: 15);
}

// abstract final class ApiConfig {
//   static const baseUrl = String.fromEnvironment(
//     'API_BASE_URL',
//     defaultValue: 'http://10.0.2.2:5080/api',
//   );
//   static const signalRHubUrl = String.fromEnvironment(
//     'SIGNALR_HUB_URL',
//     defaultValue: 'http://10.0.2.2:5080/hubs/safety-alerts',
//   );
//   static const timeout = Duration(seconds: 15);
// }

// import 'dart:io';

// abstract final class ApiConfig {
//   static const _baseUrlOverride = String.fromEnvironment('API_BASE_URL');

//   static const _hubUrlOverride = String.fromEnvironment('SIGNALR_HUB_URL');

//   // Giữ nguyên logic cũ
//   static final _localHost = Platform.isAndroid ? '10.0.2.2' : 'localhost';

//   // Thêm mới: dùng cho điện thoại thật
//   static const _lanHost = String.fromEnvironment('LAN_HOST');

//   // Nếu có LAN_HOST thì dùng LAN_HOST,
//   // nếu không thì dùng logic cũ
//   static final _host = _lanHost.isNotEmpty ? _lanHost : _localHost;

//   static final baseUrl = _baseUrlOverride.isNotEmpty
//       ? _baseUrlOverride
//       : 'http://$_host:5080/api';

//   static final signalRHubUrl = _hubUrlOverride.isNotEmpty
//       ? _hubUrlOverride
//       : 'http://$_host:5080/hubs/safety-alerts';

//   static const timeout = Duration(seconds: 15);
// }
