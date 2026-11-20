import 'dart:async';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/violation_behavior_model.dart';
import '../remote/api_client.dart';
import '../remote/violation_behavior_api.dart';

abstract interface class ViolationBehaviorRepository {
  Future<ViolationBehaviorListModel> list({
    String? search,
    String? severity,
    String? audience,
  });
}

class RemoteViolationBehaviorRepository implements ViolationBehaviorRepository {
  const RemoteViolationBehaviorRepository(this._api);

  final ViolationBehaviorApi _api;

  @override
  Future<ViolationBehaviorListModel> list({
    String? search,
    String? severity,
    String? audience,
  }) async {
    try {
      final items = <ViolationBehaviorModel>[];
      var page = 1;
      var total = 0;
      do {
        final result = await _api.list(
          search: search,
          severity: severity,
          audience: audience,
          pageNumber: page++,
        );
        total = result.totalItems;
        if (result.items.isEmpty && items.length < total) {
          throw const FormatException('Incomplete violation behavior catalog.');
        }
        items.addAll(result.items);
      } while (items.length < total);
      return ViolationBehaviorListModel(totalItems: total, items: items);
    } on ApiException catch (error) {
      throw AppFailure(
        _kind(error.statusCode),
        _message(error.statusCode),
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
        'The server returned invalid violation behavior data.',
      );
    } on Exception {
      throw const AppFailure(
        FailureKind.network,
        'Unable to load violation behaviors.',
      );
    }
  }

  static FailureKind _kind(int statusCode) => switch (statusCode) {
    400 => FailureKind.validation,
    401 || 403 => FailureKind.unauthorized,
    404 => FailureKind.notFound,
    >= 500 => FailureKind.server,
    _ => FailureKind.network,
  };

  static String _message(int statusCode) => switch (statusCode) {
    400 => 'The violation behavior request is invalid.',
    401 => 'Your session has expired. Please sign in again.',
    403 => 'Your account is not allowed to view this content.',
    >= 500 => 'The server is currently unavailable. Please try again later.',
    _ => 'Unable to load violation behaviors.',
  };
}
