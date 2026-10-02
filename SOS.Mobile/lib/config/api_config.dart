abstract final class ApiConfig {
  static const baseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'http://localhost:5080/api',
  );
  static const signalRHubUrl = String.fromEnvironment(
    'SIGNALR_HUB_URL',
    defaultValue: 'http://localhost:5080/hubs/safety-alerts',
  );
  static const timeout = Duration(seconds: 15);
}
