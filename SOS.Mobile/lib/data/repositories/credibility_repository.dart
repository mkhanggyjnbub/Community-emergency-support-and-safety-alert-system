import 'dart:async';
import 'dart:convert';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/credibility_model.dart';
import '../../models/penalty_appeal_model.dart';
import '../remote/api_client.dart';
import '../remote/credibility_api_service.dart';

abstract interface class CredibilityRepository {
  Future<CredibilityAccessStatusModel> getAccessStatus({String? targetUserId});

  Future<CredibilityModel> getCurrentCredibility({String? targetUserId});

  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  });

  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  });

  Future<CredibilityCheckInModel> getCheckInStatus();

  Future<CredibilityCheckInModel> checkIn();
}

abstract interface class PenaltyAppealRepository {
  Future<PenaltyAppealPageModel> getPenaltyAppeals(int page);
  Future<PenaltyAppealModel> getPenaltyAppeal(String id);
  Future<PenaltyAppealModel> submitPenaltyAppeal(String id, String reason);
}

class RemoteCredibilityRepository
    implements CredibilityRepository, PenaltyAppealRepository {
  const RemoteCredibilityRepository(this._apiService);

  final CredibilityApiService _apiService;

  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) => _guard(() => _apiService.fetchAccessStatus(targetUserId: targetUserId));

  @override
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) =>
      _guard(
        () => _apiService.fetchCurrentCredibility(targetUserId: targetUserId),
      );

  @override
  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) => _guard(
    () => _apiService.fetchCredibilityHistory(
      targetUserId: targetUserId,
      pageNumber: pageNumber,
      pageSize: pageSize,
      searchReason: searchReason,
    ),
  );

  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) => _guard(
    () => _apiService.createRestoreRequest(
      credibilityHistoryId: credibilityHistoryId,
      requestContent: requestContent,
    ),
  );

  @override
  Future<CredibilityCheckInModel> getCheckInStatus() =>
      _guard(_apiService.fetchCheckInStatus);

  @override
  Future<CredibilityCheckInModel> checkIn() => _guard(_apiService.checkIn);

  @override
  Future<PenaltyAppealPageModel> getPenaltyAppeals(int page) =>
      _guard(() => _apiService.fetchPenaltyAppeals(page));

  @override
  Future<PenaltyAppealModel> getPenaltyAppeal(String id) =>
      _guard(() => _apiService.fetchPenaltyAppeal(id));

  @override
  Future<PenaltyAppealModel> submitPenaltyAppeal(String id, String reason) =>
      _guard(() => _apiService.submitPenaltyAppeal(id, reason));

  Future<T> _guard<T>(Future<T> Function() request) async {
    try {
      return await request();
    } on ApiException catch (error) {
      throw AppFailure(
        _failureKind(error.statusCode),
        error.statusCode == 409
            ? _messageForStatus(error.statusCode)
            : _apiMessage(error) ?? _messageForStatus(error.statusCode),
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
        'The server returned invalid credibility data.',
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
    400 => 'The restore request information is invalid.',
    401 => 'Your session has expired. Please sign in again.',
    403 => 'You do not have permission to perform this action.',
    404 => 'The point history entry could not be found.',
    409 => 'A restore request for this deduction is already pending.',
    >= 500 => 'The server is currently unavailable. Please try again later.',
    _ => 'Unable to process the request. Please try again.',
  };

  static String? _apiMessage(ApiException error) {
    try {
      final decoded = jsonDecode(error.message);
      if (decoded is Map<String, dynamic>) {
        final message = decoded['message'] ?? decoded['Message'];
        if (message is String && message.trim().isNotEmpty) {
          return message;
        }
      }
    } on FormatException {
      return null;
    }
    return null;
  }
}
