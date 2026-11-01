import 'dart:async';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/supporter_performance_model.dart';
import '../remote/api_client.dart';
import '../remote/supporter_performance_api.dart';

abstract interface class SupporterPerformanceRepository {
  Future<SupporterPerformanceModel> getPerformance();
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  });
  Future<void> requestRestore(String historyId, String content);
}

class RemoteSupporterPerformanceRepository
    implements SupporterPerformanceRepository {
  const RemoteSupporterPerformanceRepository(this._api);
  final SupporterPerformanceApi _api;

  @override
  Future<SupporterPerformanceModel> getPerformance() =>
      _guard(_api.getPerformance);

  @override
  Future<SupportPointHistoryPageModel> getHistory({
    int pageNumber = 1,
    int pageSize = 10,
  }) =>
      _guard(() => _api.getHistory(pageNumber: pageNumber, pageSize: pageSize));

  @override
  Future<void> requestRestore(String historyId, String content) =>
      _guard(() => _api.requestRestore(historyId, content));

  Future<T> _guard<T>(Future<T> Function() request) async {
    try {
      return await request();
    } on ApiException catch (error) {
      throw AppFailure(
        _failureKind(error.statusCode),
        _messageForStatus(error.statusCode),
        statusCode: error.statusCode,
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'The server took too long to respond. Please try again.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the server. Check your network connection.',
      );
    } on FormatException {
      throw const AppFailure(
        FailureKind.server,
        'The server returned invalid supporter performance data.',
      );
    } on Exception {
      throw const AppFailure(
        FailureKind.network,
        'Unable to load supporter performance.',
      );
    }
  }

  static FailureKind _failureKind(int statusCode) => switch (statusCode) {
    400 => FailureKind.validation,
    401 || 403 => FailureKind.unauthorized,
    404 => FailureKind.notFound,
    409 => FailureKind.conflict,
    >= 500 => FailureKind.server,
    _ => FailureKind.network,
  };

  static String _messageForStatus(int statusCode) => switch (statusCode) {
    400 => 'The supporter performance request is invalid.',
    401 => 'Your session has expired. Please sign in again.',
    403 => 'You do not have permission to perform this action.',
    404 => 'The requested supporter data could not be found.',
    409 => 'A restore request for this deduction is already pending.',
    >= 500 => 'The server is currently unavailable. Please try again later.',
    _ => 'Unable to load supporter performance.',
  };
}
