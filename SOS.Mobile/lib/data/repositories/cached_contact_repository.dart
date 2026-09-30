import 'dart:async';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/app_failure.dart';
import '../../models/contact_model.dart';
import '../../models/user_model.dart';
import '../local/dao/contact_dao.dart';
import '../remote/api_client.dart';
import '../remote/contact_api.dart';
import 'contact_repository.dart';

class CachedContactRepository implements ContactRepository {
  const CachedContactRepository(this._dao, this._api);

  final ContactDao _dao;
  final ContactApi _api;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async {
    if (!isCurrentSession()) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    try {
      final contacts = await _api.getContacts();
      if (!isCurrentSession()) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
        );
      }
      await _dao.replaceForOwner(user, contacts);
      return contacts;
    } on ApiException catch (error) {
      if (error.statusCode == 401 || error.statusCode == 403) {
        throw AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
          statusCode: error.statusCode,
        );
      }
      if (error.statusCode >= 500) {
        return _cachedOrFail(user.id, isCurrentSession);
      }
      throw AppFailure(
        FailureKind.server,
        'Failed to load contacts.',
        statusCode: error.statusCode,
      );
    } on SocketException {
      return _cachedOrFail(user.id, isCurrentSession);
    } on http.ClientException {
      return _cachedOrFail(user.id, isCurrentSession);
    } on TimeoutException {
      return _cachedOrFail(user.id, isCurrentSession);
    } on FormatException {
      throw const AppFailure(FailureKind.server, 'Failed to load contacts.');
    } on TypeError {
      throw const AppFailure(FailureKind.server, 'Failed to load contacts.');
    }
  }

  Future<List<ContactModel>> _cachedOrFail(
    String userId,
    bool Function() isCurrentSession,
  ) async {
    if (!isCurrentSession()) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    final cached = await _dao.getByOwner(userId);
    if (cached.isNotEmpty || await _dao.hasSnapshot(userId)) return cached;
    throw const AppFailure(
      FailureKind.network,
      'Failed to load contacts. Check your connection and try again.',
    );
  }
}
