import 'dart:convert';

import 'package:http/http.dart' as http;

import '../../config/api_config.dart';

class ApiClient {
  ApiClient({http.Client? client, this.accessTokenProvider})
    : _client = client ?? http.Client();

  final http.Client _client;
  final Future<String?> Function()? accessTokenProvider;

  void close() => _client.close();

  Future<Object?> get(String path, {Map<String, String>? headers}) =>
      _send('GET', path, headers: headers);

  Future<Object?> post(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => _send('POST', path, body: body, headers: headers);

  Future<Object?> put(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => _send('PUT', path, body: body, headers: headers);

  Future<Object?> patch(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => _send('PATCH', path, body: body, headers: headers);

  Future<Object?> delete(String path, {Map<String, String>? headers}) =>
      _send('DELETE', path, headers: headers);

  Future<List<int>> getBytes(
    String path, {
    Map<String, String>? headers,
  }) async {
    final request = http.Request('GET', Uri.parse('${ApiConfig.baseUrl}$path'))
      ..headers['Accept'] = '*/*';
    final token = await accessTokenProvider?.call();
    if (token != null && token.isNotEmpty) {
      request.headers['Authorization'] = 'Bearer $token';
    }
    if (headers != null) request.headers.addAll(headers);

    final response = await _client.send(request).timeout(ApiConfig.timeout);
    final bytes = await response.stream.toBytes().timeout(ApiConfig.timeout);
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw ApiException(response.statusCode, utf8.decode(bytes));
    }
    return bytes;
  }

  Future<Object?> uploadFile(
    String path, {
    required String filePath,
    required Map<String, String> fields,
    String fileField = 'file',
    Map<String, String>? headers,
  }) async {
    final request = http.MultipartRequest(
      'POST',
      Uri.parse('${ApiConfig.baseUrl}$path'),
    )..headers['Accept'] = 'application/json';
    final token = await accessTokenProvider?.call();
    if (token != null && token.isNotEmpty) {
      request.headers['Authorization'] = 'Bearer $token';
    }
    if (headers != null) {
      request.headers.addAll(headers);
    }
    request.fields.addAll(fields);
    request.files.add(await http.MultipartFile.fromPath(fileField, filePath));

    final response = await _client.send(request).timeout(ApiConfig.timeout);
    final content = await response.stream.bytesToString().timeout(
      ApiConfig.timeout,
    );
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw ApiException(response.statusCode, content);
    }
    return content.isEmpty ? null : jsonDecode(content);
  }

  Future<Object?> putMultipart(
    String path, {
    required Map<String, String> fields,
    String? filePath,
    String fileField = 'avatar',
  }) async {
    final request = http.MultipartRequest(
      'PUT',
      Uri.parse('${ApiConfig.baseUrl}$path'),
    )..headers['Accept'] = 'application/json';
    final token = await accessTokenProvider?.call();
    if (token != null && token.isNotEmpty) {
      request.headers['Authorization'] = 'Bearer $token';
    }
    request.fields.addAll(fields);
    if (filePath != null && filePath.isNotEmpty) {
      request.files.add(await http.MultipartFile.fromPath(fileField, filePath));
    }

    final response = await _client.send(request).timeout(ApiConfig.timeout);
    final content = await response.stream.bytesToString().timeout(
      ApiConfig.timeout,
    );
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw ApiException(response.statusCode, content);
    }
    return content.isEmpty ? null : jsonDecode(content);
  }

  Future<Object?> _send(
    String method,
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) async {
    final request = http.Request(method, Uri.parse('${ApiConfig.baseUrl}$path'))
      ..headers['Accept'] = 'application/json';
    final token = await accessTokenProvider?.call();
    if (token != null && token.isNotEmpty) {
      request.headers['Authorization'] = 'Bearer $token';
    }
    if (headers != null) {
      request.headers.addAll(headers);
    }

    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }

    final response = await _client.send(request).timeout(ApiConfig.timeout);
    final content = await response.stream.bytesToString().timeout(
      ApiConfig.timeout,
    );

    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw ApiException(response.statusCode, content);
    }

    return content.isEmpty ? null : jsonDecode(content);
  }
}

class ApiException implements Exception {
  const ApiException(this.statusCode, this.message);

  final int statusCode;
  final String message;

  @override
  String toString() => 'API $statusCode: $message';
}
