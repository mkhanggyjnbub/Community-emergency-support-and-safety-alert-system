import 'dart:convert';

import 'package:http/http.dart' as http;

import '../../config/api_config.dart';

class ApiClient {
  ApiClient({
    http.Client? client,
    this.accessTokenProvider,
    this.sessionVersionProvider,
  }) : _client = client ?? http.Client();

  final http.Client _client;
  final Future<String?> Function()? accessTokenProvider;
  final int Function()? sessionVersionProvider;
  Future<bool> Function()? refreshSession;
  Future<void> Function()? onUnauthorized;
  Future<bool>? _refreshFuture;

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
    final response = await _perform(
      path,
      () async =>
          http.Request('GET', _uri(path))
            ..headers.addAll({'Accept': '*/*', ...?headers}),
    );
    return response.bodyBytes;
  }

  Future<Object?> uploadFile(
    String path, {
    required String filePath,
    required Map<String, String> fields,
    Map<String, String>? headers,
    String fileField = 'file',
  }) => _multipart('POST', path, fields, filePath, fileField, headers);

  Future<Object?> putMultipart(
    String path, {
    String? filePath,
    required Map<String, String> fields,
    String fileField = 'file',
  }) => _multipart('PUT', path, fields, filePath, fileField);

  Future<Object?> postMultipart(
    String path, {
    String? filePath,
    required Map<String, String> fields,
    String fileField = 'file',
  }) => _multipart('POST', path, fields, filePath, fileField);

  Future<Object?> _multipart(
    String method,
    String path,
    Map<String, String> fields,
    String? filePath,
    String fileField, [
    Map<String, String>? headers,
  ]) async {
    final response = await _perform(path, () async {
      // A fresh request is needed after authentication because streams are single use.
      final request = http.MultipartRequest(method, _uri(path))
        ..headers['Accept'] = 'application/json'
        ..fields.addAll(fields);
      if (headers != null) request.headers.addAll(headers);
      if (filePath != null) {
        request.files.add(
          await http.MultipartFile.fromPath(fileField, filePath),
        );
      }
      return request;
    });
    return _decode(response);
  }

  Uri _uri(String path) => Uri.parse('${ApiConfig.baseUrl}$path');

  Future<Object?> _send(
    String method,
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) async {
    final response = await _perform(path, () async {
      final request = http.Request(method, _uri(path))
        ..headers['Accept'] = 'application/json';
      if (headers != null) request.headers.addAll(headers);
      if (body != null) {
        request.headers['Content-Type'] = 'application/json';
        request.body = jsonEncode(body);
      }
      return request;
    });
    return _decode(response);
  }

  Object? _decode(http.Response response) {
    final body = utf8.decode(response.bodyBytes);
    return body.isEmpty ? null : jsonDecode(body);
  }

  Future<http.Response> _perform(
    String path,
    Future<http.BaseRequest> Function() buildRequest,
  ) async {
    final version = sessionVersionProvider?.call();
    final publicAuth =
        path.startsWith('/auth/') &&
        path != '/auth/change-password' &&
        path != '/auth/session';
    for (var attempt = 0; attempt < 2; attempt++) {
      if (version != sessionVersionProvider?.call()) {
        throw const ApiException(401, 'Session changed.');
      }
      final token = await accessTokenProvider?.call();
      final request = await buildRequest();
      if (token != null && token.isNotEmpty) {
        request.headers['Authorization'] = 'Bearer $token';
      }
      final stream = await _client.send(request).timeout(ApiConfig.timeout);
      final response = await http.Response.fromStream(
        stream,
      ).timeout(ApiConfig.timeout);
      if (version != sessionVersionProvider?.call()) {
        throw const ApiException(401, 'Session changed.');
      }
      if (response.statusCode == 401 &&
          !publicAuth &&
          token != null &&
          attempt == 0 &&
          refreshSession != null) {
        final currentToken = await accessTokenProvider?.call();
        if (currentToken != null && currentToken != token) continue;
        final refreshed = await _refresh();
        if (version != sessionVersionProvider?.call()) {
          throw const ApiException(401, 'Session changed.');
        }
        if (refreshed) continue;
      }
      if (response.statusCode == 401 && !publicAuth) {
        await onUnauthorized?.call();
      }
      if (response.statusCode < 200 || response.statusCode >= 300) {
        throw ApiException(
          response.statusCode,
          utf8.decode(response.bodyBytes),
          retryAfterSeconds: int.tryParse(
            response.headers['retry-after'] ?? '',
          ),
        );
      }
      return response;
    }
    throw const ApiException(401, 'Please sign in again.');
  }

  Future<bool> _refresh() async {
    if (_refreshFuture != null) return _refreshFuture!;
    final pending = refreshSession!();
    _refreshFuture = pending;
    try {
      return await pending;
    } finally {
      if (identical(_refreshFuture, pending)) _refreshFuture = null;
    }
  }
}

class ApiException implements Exception {
  const ApiException(this.statusCode, this.message, {this.retryAfterSeconds});
  final int statusCode;
  final String message;
  final int? retryAfterSeconds;

  @override
  String toString() => 'API $statusCode: $message';
}
