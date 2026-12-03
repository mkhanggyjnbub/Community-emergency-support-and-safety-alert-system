import 'dart:convert';
import 'dart:async';

import '../../models/app_failure.dart';

import 'package:http/http.dart' as http;

import '../../config/api_config.dart';

class ApiClient {
  ApiClient({
    http.Client? client,
    http.Client? backgroundClient,
    this.accessTokenProvider,
    this.sessionVersionProvider,
  }) : _client = client ?? http.Client(),
       _backgroundClient = backgroundClient ?? http.Client();

  final http.Client _client;
  final http.Client _backgroundClient;
  final Set<Completer<void>> _backgroundAborts = {};
  final List<Completer<void>> _backgroundWaiters = [];
  bool _backgroundPaused = false;
  int _backgroundEpoch = 0;
  int _backgroundActive = 0;

  void setBackgroundPaused(bool paused) {
    if (_backgroundPaused == paused) return;
    _backgroundPaused = paused;
    if (paused) cancelBackgroundReads();
  }

  void cancelBackgroundReads() {
    _backgroundEpoch++;
    for (final abort in _backgroundAborts) {
      if (!abort.isCompleted) abort.complete();
    }
    for (final waiter in _backgroundWaiters) {
      if (!waiter.isCompleted) waiter.complete();
    }
    _backgroundWaiters.clear();
  }

  Future<Object?> _backgroundGet(
    String path,
    Map<String, String>? headers,
  ) async {
    final epoch = _backgroundEpoch;
    void check() {
      if (_backgroundPaused || epoch != _backgroundEpoch) {
        throw const BackgroundReadDeferred();
      }
    }

    check();
    while (_backgroundActive >= 2) {
      final waiter = Completer<void>();
      _backgroundWaiters.add(waiter);
      await waiter.future;
      check();
    }
    _backgroundActive++;
    final abort = Completer<void>();
    _backgroundAborts.add(abort);
    try {
      final response = await _perform(
        path,
        () async =>
            http.AbortableRequest('GET', _uri(path), abortTrigger: abort.future)
              ..headers.addAll({'Accept': 'application/json', ...?headers}),
        client: _backgroundClient,
        checkCurrent: check,
      );
      check();
      return _decode(response);
    } on http.RequestAbortedException {
      throw const BackgroundReadDeferred();
    } finally {
      if (!abort.isCompleted) abort.complete();
      _backgroundAborts.remove(abort);
      _backgroundActive--;
      if (_backgroundWaiters.isNotEmpty) {
        _backgroundWaiters.removeAt(0).complete();
      }
    }
  }

  final Future<String?> Function()? accessTokenProvider;
  final int Function()? sessionVersionProvider;
  Future<bool> Function()? refreshSession;
  Future<void> Function()? onUnauthorized;
  Future<bool>? _refreshFuture;

  void close() {
    _backgroundPaused = true;
    cancelBackgroundReads();
    _backgroundClient.close();
    _client.close();
  }

  Future<Object?> get(
    String path, {
    Map<String, String>? headers,
    bool background = false,
  }) => background
      ? _backgroundGet(path, headers)
      : _send('GET', path, headers: headers);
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
  Future<Object?> delete(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => _send('DELETE', path, body: body, headers: headers);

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
    String? fileContentType,
  }) => _multipart(
    'POST',
    path,
    fields,
    filePath,
    fileField,
    null,
    fileContentType,
  );

  /// Sends memory-only attachments; rebuilds the request after token refresh.
  Future<Object?> postMultipartBytes(
    String path, {
    required Map<String, List<int>> files,
  }) async {
    final response = await _perform(path, () async {
      final request = http.MultipartRequest('POST', _uri(path))
        ..headers['Accept'] = 'application/json';
      for (final entry in files.entries) {
        request.files.add(
          http.MultipartFile.fromBytes(
            entry.key,
            entry.value,
            filename: '${entry.key}.bin',
          ),
        );
      }
      return request;
    });
    return _decode(response);
  }

  Future<Object?> _multipart(
    String method,
    String path,
    Map<String, String> fields,
    String? filePath,
    String fileField, [
    Map<String, String>? headers,
    String? fileContentType,
  ]) async {
    final response = await _perform(path, () async {
      // A fresh request is needed after authentication because streams are single use.
      final request = http.MultipartRequest(method, _uri(path))
        ..headers['Accept'] = 'application/json'
        ..fields.addAll(fields);
      if (headers != null) request.headers.addAll(headers);
      if (filePath != null) {
        request.files.add(
          await http.MultipartFile.fromPath(
            fileField,
            filePath,
            contentType: fileContentType == null
                ? null
                : http.MediaType.parse(fileContentType),
          ),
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
    Future<http.BaseRequest> Function() buildRequest, {
    http.Client? client,
    void Function()? checkCurrent,
  }) async {
    final version = sessionVersionProvider?.call();
    final publicAuth =
        path.startsWith('/auth/') &&
        path != '/auth/change-password' &&
        path != '/auth/device-login/pending' &&
        path != '/auth/device-login/decision' &&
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
      checkCurrent?.call();
      if (version != sessionVersionProvider?.call()) {
        throw const ApiException(401, 'Session changed.');
      }
      final stream = await (client ?? _client)
          .send(request)
          .timeout(ApiConfig.timeout);
      final response = await http.Response.fromStream(stream)
          .timeout(ApiConfig.timeout);
      if (version != sessionVersionProvider?.call()) {
        throw const ApiException(401, 'Session changed.');
      }
      checkCurrent?.call();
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
        final responseBody = utf8.decode(response.bodyBytes);
        throw ApiException(
          response.statusCode,
          responseBody,
          code: _errorField(responseBody, 'code'),
          retryAfterSeconds:
              int.tryParse(response.headers['retry-after'] ?? '') ??
              int.tryParse(
                _errorField(responseBody, 'retryAfterSeconds') ?? '',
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
  const ApiException(
    this.statusCode,
    this.message, {
    this.code,
    this.retryAfterSeconds,
  });
  final int statusCode;
  final String message;
  final String? code;
  final int? retryAfterSeconds;

  @override
  String toString() => 'API $statusCode: $message';
}

String? _errorField(String responseBody, String name) {
  try {
    final decoded = jsonDecode(responseBody);
    final value = decoded is Map ? decoded[name] : null;
    return value?.toString();
  } catch (_) {
    return null;
  }
}
