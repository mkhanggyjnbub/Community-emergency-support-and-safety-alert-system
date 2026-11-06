import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/app_failure.dart';
import '../remote/api_client.dart';

Future<T> guardRemoteRequest<T>(Future<T> Function() request) async {
  try {
    return await request();
  } on ApiException catch (error) {
    throw AppFailure(
      _failureKind(error.statusCode),
      _responseMessage(error.message),
      statusCode: error.statusCode,
      code: error.code,
      retryAfterSeconds: error.retryAfterSeconds,
    );
  } on TimeoutException {
    throw const AppFailure(
      FailureKind.network,
      'The server did not respond in time. Check your network connection.',
    );
  } on SocketException {
    throw const AppFailure(
      FailureKind.network,
      'Cannot connect to the server. Check your network connection.',
    );
  } on http.ClientException {
    throw const AppFailure(
      FailureKind.network,
      'Cannot connect to the server. Check your network connection.',
    );
  } on FormatException {
    throw const AppFailure(
      FailureKind.server,
      'The server returned invalid data.',
    );
  } on TypeError {
    throw const AppFailure(
      FailureKind.server,
      'The server returned invalid data.',
    );
  }
}

FailureKind _failureKind(int statusCode) => switch (statusCode) {
  400 || 422 => FailureKind.validation,
  401 || 403 => FailureKind.unauthorized,
  404 => FailureKind.notFound,
  409 => FailureKind.conflict,
  408 || 429 => FailureKind.network,
  _ => FailureKind.server,
};

String _responseMessage(String responseBody) {
  try {
    final decoded = jsonDecode(responseBody);
    if (decoded is Map && decoded['message'] is String) {
      final message = (decoded['message'] as String).trim();
      if (message.isNotEmpty) return message;
    }
  } catch (_) {
    // A non-JSON response can still contain a useful server message.
  }
  final message = responseBody.trim();
  return message.isEmpty ? 'Request failed.' : message;
}
