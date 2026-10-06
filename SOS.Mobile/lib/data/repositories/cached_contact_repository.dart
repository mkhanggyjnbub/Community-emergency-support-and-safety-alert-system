import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/app_failure.dart';
import '../../models/contact_model.dart';
import '../../models/contact_settings.dart';
import '../../models/user_model.dart';
import '../local/dao/contact_dao.dart';
import '../remote/api_client.dart';
import '../remote/contact_api.dart';
import 'contact_repository.dart';

class CachedContactRepository
    implements
        ContactManagementRepository,
        ContactSettingsRepository,
        EmergencyContactRepository {
  const CachedContactRepository(this._dao, this._api);

  final ContactDao _dao;
  final ContactApi _api;

  @override
  Future<List<ContactModel>> getCachedEmergencyContacts(String ownerUserId) =>
      _dao.getByOwner(ownerUserId);

  @override
  Future<ContactModel> createContact(
    UserModel user,
    String name,
    String phone, {
    required bool Function() isCurrentSession,
  }) => _mutate(
    user,
    isCurrentSession,
    () => _api.createContact(name, phone),
    (contacts, created) => [...contacts, created],
  );

  @override
  Future<ContactModel> updateContact(
    UserModel user,
    String id,
    String name,
    String phone, {
    required bool Function() isCurrentSession,
  }) => _mutate(
    user,
    isCurrentSession,
    () => _api.updateContact(id, name, phone),
    (contacts, updated) =>
        contacts.map((item) => item.contactId == id ? updated : item).toList(),
  );

  @override
  Future<void> deleteContact(
    UserModel user,
    String id, {
    required bool Function() isCurrentSession,
  }) async {
    await _mutate<bool>(
      user,
      isCurrentSession,
      () async {
        await _api.deleteContact(id);
        return true;
      },
      (contacts, _) => contacts.where((item) => item.contactId != id).toList(),
    );
  }

  Future<T> _mutate<T>(
    UserModel user,
    bool Function() isCurrentSession,
    Future<T> Function() operation,
    List<ContactModel> Function(List<ContactModel>, T) update,
  ) async {
    if (!isCurrentSession()) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Vui lòng đăng nhập lại.',
      );
    }
    try {
      final result = await operation();
      if (!isCurrentSession()) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Vui lòng đăng nhập lại.',
        );
      }
      final cached = await _dao.getByOwner(user.id);
      await _dao.replaceForOwner(user, update(cached, result));
      return result;
    } on ApiException catch (error) {
      throw AppFailure(
        error.statusCode == 400
            ? FailureKind.validation
            : error.statusCode == 401 || error.statusCode == 403
            ? FailureKind.unauthorized
            : error.statusCode == 404
            ? FailureKind.notFound
            : error.statusCode == 409
            ? FailureKind.conflict
            : FailureKind.server,
        error.statusCode == 400
            ? _validationMessage(error.message)
            : error.statusCode == 409
            ? 'Liên hệ đã thay đổi. Hãy tải lại.'
            : 'Không thể lưu liên hệ.',
        statusCode: error.statusCode,
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Cần kết nối mạng để lưu liên hệ.',
      );
    } on http.ClientException {
      throw const AppFailure(
        FailureKind.network,
        'Cần kết nối mạng để lưu liên hệ.',
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'Kết nối quá hạn. Hãy thử lại.',
      );
    }
  }

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async {
    if (!isCurrentSession()) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    try {
      final settings = await _api.getSettings();
      if (!isCurrentSession()) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
        );
      }
      await _dao.replaceForOwner(user, settings.contacts);
      return settings;
    } on ApiException catch (error) {
      if (error.statusCode >= 500) {
        throw AppFailure(
          FailureKind.server,
          'Không thể tải cài đặt liên hệ. Vui lòng thử lại.',
          statusCode: error.statusCode,
        );
      }
      throw AppFailure(
        error.statusCode == 401 || error.statusCode == 403
            ? FailureKind.unauthorized
            : FailureKind.server,
        'Failed to load contact settings.',
        statusCode: error.statusCode,
      );
    } on SocketException {
      return _cachedSettingsOrFail(user, isCurrentSession);
    } on http.ClientException {
      return _cachedSettingsOrFail(user, isCurrentSession);
    } on TimeoutException {
      return _cachedSettingsOrFail(user, isCurrentSession);
    } on FormatException {
      throw const AppFailure(
        FailureKind.server,
        'Không thể đọc cài đặt liên hệ.',
      );
    } on TypeError {
      throw const AppFailure(
        FailureKind.server,
        'Không thể đọc cài đặt liên hệ.',
      );
    }
  }

  Future<ContactSettings> _cachedSettingsOrFail(
    UserModel user,
    bool Function() isCurrentSession,
  ) async => ContactSettings(
    await _cachedOrFail(user.id, isCurrentSession),
    user.contentTemplate,
    null,
  );

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) async {
    if (!isCurrentSession()) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    try {
      final settings = await _api.saveSettings(body);
      if (!isCurrentSession()) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
        );
      }
      await _dao.replaceForOwner(user, settings.contacts);
      return settings;
    } on ApiException catch (error) {
      throw AppFailure(
        error.statusCode == 400
            ? FailureKind.validation
            : error.statusCode == 401 || error.statusCode == 403
            ? FailureKind.unauthorized
            : error.statusCode == 404
            ? FailureKind.notFound
            : error.statusCode == 409
            ? FailureKind.conflict
            : FailureKind.server,
        error.statusCode == 400
            ? _validationMessage(error.message)
            : error.statusCode == 409
            ? 'Cài đặt đã thay đổi. Hãy tải lại.'
            : 'Không thể lưu cài đặt.',
        statusCode: error.statusCode,
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Cần kết nối mạng để lưu cài đặt.',
      );
    } on http.ClientException {
      throw const AppFailure(
        FailureKind.network,
        'Cần kết nối mạng để lưu cài đặt.',
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'Kết nối quá hạn. Hãy thử lại.',
      );
    } on FormatException {
      throw const AppFailure(
        FailureKind.server,
        'Không thể đọc cài đặt liên hệ.',
      );
    } on TypeError {
      throw const AppFailure(
        FailureKind.server,
        'Không thể đọc cài đặt liên hệ.',
      );
    }
  }

  String _validationMessage(String body) {
    try {
      final value = jsonDecode(body);
      if (value is Map && value['message'] is String) {
        return value['message'] as String;
      }
    } on FormatException {
      // Keep the localized generic message for non-JSON errors.
    }
    return 'Dữ liệu liên hệ không hợp lệ.';
  }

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
        throw AppFailure(
          FailureKind.server,
          'Không thể tải liên hệ. Vui lòng thử lại.',
          statusCode: error.statusCode,
        );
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
