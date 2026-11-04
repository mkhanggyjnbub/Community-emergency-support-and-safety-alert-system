import 'dart:async';
import 'dart:convert';
import 'dart:io';
import '../../models/ekyc_model.dart';
import '../../models/app_failure.dart';
import '../remote/ekyc_api.dart';
import '../remote/api_client.dart';

abstract interface class EkycRepository {
  Future<EkycConfiguration> configuration();
  Future<EkycResult?> get(String? id);
  Future<EkycResult> create(
    String requestId,
    String consentVersion,
    String expectedProvider,
  );
  Future<void> submit(String id, Map<String, List<int>> photos);
}

class RemoteEkycRepository implements EkycRepository {
  const RemoteEkycRepository(this.api);
  final EkycApi api;
  Future<Object?> _call(Future<Object?> Function() action) async {
    try {
      final response = await action();
      if (response is! Map || response['success'] != true) {
        throw const AppFailure(
          FailureKind.server,
          'Identity verification is unavailable.',
        );
      }
      return response['data'];
    } on ApiException catch (e) {
      String? message;
      try {
        final body = jsonDecode(e.message);
        if (body is Map && body['message'] is String) {
          message = body['message'] as String;
        }
      } catch (_) {
        /* Never display raw response. */
      }
      throw AppFailure(
        e.statusCode == 401 || e.statusCode == 403
            ? FailureKind.unauthorized
            : FailureKind.server,
        message ??
            'Identity verification could not complete. Refresh the same session before retrying.',
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'The request timed out. Refresh the same session before retrying.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Check your connection and refresh the same session.',
      );
    } on FormatException {
      throw const AppFailure(
        FailureKind.server,
        'The verification response could not be read.',
      );
    }
  }

  @override
  Future<EkycConfiguration> configuration() async => EkycConfiguration.fromJson(
    Map<String, dynamic>.from((await _call(api.configuration)) as Map),
  );
  @override
  Future<EkycResult?> get(String? id) async {
    final value = await _call(() => id == null ? api.latest() : api.get(id));
    return value == null
        ? null
        : EkycResult.fromJson(Map<String, dynamic>.from(value as Map));
  }

  @override
  Future<EkycResult> create(
    String requestId,
    String consentVersion,
    String expectedProvider,
  ) async => EkycResult.fromJson(
    Map<String, dynamic>.from(
      (await _call(
            () => api.create(requestId, consentVersion, expectedProvider),
          ))
          as Map,
    ),
  );
  @override
  Future<void> submit(String id, Map<String, List<int>> photos) async {
    await _call(() => api.submit(id, photos));
  }
}
