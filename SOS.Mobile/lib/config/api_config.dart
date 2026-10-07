abstract final class ApiConfig {
  static const baseUrl = 'http://10.180.162.113:5000/api';
  static const signalRHubUrl = 'http://10.180.162.113:5000/hubs/safety-alerts';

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
