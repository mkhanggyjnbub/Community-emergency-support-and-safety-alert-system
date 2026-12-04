import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;

import '../../config/api_config.dart';
import '../../models/staff_api_error.dart';

class ApiClient {
  ApiClient({http.Client? client, String baseUrl = ApiConfig.baseUrl})
    : _client = client ?? http.Client(),
      _baseUrl = Uri.parse(baseUrl.replaceFirst(RegExp(r'/+$'), ''));

  final Uri _baseUrl;
  final http.Client _client;

  Future<Object?> send(
    String method,
    String path, {
    String? accessToken,
    Map<String, String>? body,
  }) async {
    final request =
        http.Request(method, _baseUrl.replace(path: '${_baseUrl.path}/$path'))
          ..followRedirects = false
          ..headers['Accept'] = 'application/json';
    if (accessToken != null) {
      request.headers['Authorization'] = 'Bearer $accessToken';
    }
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }

    try {
      final response = await _client
          .send(request)
          .then(http.Response.fromStream)
          .timeout(const Duration(seconds: 20));
      if (response.statusCode < 200 || response.statusCode >= 300) {
        throw StaffApiError(switch (response.statusCode) {
          401 => 'Your staff session has expired.',
          403 => 'This account cannot access the staff app.',
          404 => 'This item is no longer available.',
          429 => 'Too many requests. Try again in a moment.',
          _ => 'The server could not complete the request.',
        }, response.statusCode);
      }
      return response.bodyBytes.isEmpty
          ? null
          : jsonDecode(utf8.decode(response.bodyBytes));
    } on TimeoutException {
      throw const StaffApiError('The server took too long to respond.');
    } on http.ClientException {
      throw const StaffApiError('Could not connect to Community SOS.');
    }
  }

  void close() => _client.close();
}
