abstract final class ApiConfig {
  static const baseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'https://sos-api-4v5z.onrender.com/api',
  );

  static const _hubUrl = String.fromEnvironment('SIGNALR_HUB_URL');

  static String signalRHubUrl(String apiBaseUrl) => _hubUrl.isNotEmpty
      ? _hubUrl
      : Uri.parse(apiBaseUrl).replace(path: '/hubs/safety-alerts').toString();
}
