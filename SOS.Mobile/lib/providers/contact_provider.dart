import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/contact_repository.dart';
import '../models/app_failure.dart';
import '../models/contact_model.dart';
import '../models/user_model.dart';
import '../services/device_contacts_service.dart';
import 'session_provider.dart';

enum ContactLoadState { idle, loading, loaded, error }

class ContactProvider extends ChangeNotifier {
  ContactProvider(
    this._repository,
    this._session, {
    DeviceContactsService? deviceContacts,
  }) : _deviceContacts = deviceContacts ?? DeviceContactsService() {
    _session.addListener(_onSessionChanged);
    final user = _session.currentUser;
    if (_session.hasAuthenticatedSession && user != null) {
      unawaited(load(user));
    }
  }

  final ContactRepository _repository;
  final SessionProvider _session;
  final DeviceContactsService _deviceContacts;
  ContactLoadState state = ContactLoadState.idle;
  List<ContactModel> contacts = const [];
  DateTime? settingsUpdatedAt;
  bool saving = false;
  AppFailure? failure;
  String? _userId;
  String? get ownerUserId => _userId;
  int _revision = 0;
  bool _disposed = false;

  @override
  void notifyListeners() {
    if (!_disposed) super.notifyListeners();
  }

  Future<void> load(UserModel user) async {
    if (!_session.hasAuthenticatedSession ||
        _session.currentUser?.id != user.id) {
      return;
    }
    // Do not let a background summary refresh race with an in-flight edit and
    // restore the pre-edit snapshot after the save finishes.
    if (saving && _userId == user.id) return;
    if (_userId != user.id) {
      contacts = const [];
      _userId = user.id;
    }
    final revision = ++_revision;
    state = ContactLoadState.loading;
    failure = null;
    notifyListeners();
    try {
      bool isCurrentSession() =>
          revision == _revision &&
          _session.hasAuthenticatedSession &&
          _session.currentUser?.id == user.id;
      final loaded = _repository is ContactSettingsRepository
          ? await (_repository as ContactSettingsRepository).getSettings(
              user,
              isCurrentSession: isCurrentSession,
            )
          : null;
      final legacyContacts = loaded == null
          ? await _repository.getContacts(
              user,
              isCurrentSession: isCurrentSession,
            )
          : null;
      if (revision != _revision || _userId != user.id) return;
      contacts = loaded?.contacts ?? legacyContacts ?? [];
      settingsUpdatedAt = loaded?.settingsUpdatedAt;
      if (revision != _revision || _userId != user.id) return;
      state = ContactLoadState.loaded;
    } on AppFailure catch (error) {
      if (revision != _revision || _userId != user.id) return;
      failure = error;
      state = ContactLoadState.error;
    } catch (_) {
      if (revision != _revision || _userId != user.id) return;
      failure = const AppFailure(
        FailureKind.server,
        'Failed to load contacts.',
      );
      state = ContactLoadState.error;
    } finally {
      if (revision == _revision) notifyListeners();
    }
  }

  Future<void> save(
    List<Map<String, dynamic>> draft, {
    String? expectedOwnerUserId,
  }) async {
    final user = _session.currentUser;
    final revision = settingsUpdatedAt;
    if (user == null) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    if (expectedOwnerUserId != null && expectedOwnerUserId != user.id) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    final sosContent = user.contentTemplate;
    if (state != ContactLoadState.loaded || _userId != user.id) {
      throw const AppFailure(
        FailureKind.validation,
        'Load the contact list before saving.',
      );
    }
    if (saving) {
      throw const AppFailure(
        FailureKind.conflict,
        'Settings are being saved. Please wait.',
      );
    }
    if (_repository is! ContactSettingsRepository) {
      throw const AppFailure(
        FailureKind.server,
        'Unable to save contact settings. Please try again.',
      );
    }
    // Invalidate reads that started before this mutation. Their repository
    // result must not overwrite the newly saved contact list.
    final sessionRevision = ++_revision;
    saving = true;
    notifyListeners();
    try {
      // Saving local preferences also works on devices without SMS/call
      // support. The emergency dispatcher checks permissions before sending.
      final repository = _repository as ContactSettingsRepository;
      bool isCurrentSession() =>
          !_disposed &&
          sessionRevision == _revision &&
          _session.hasAuthenticatedSession &&
          _session.currentUser?.id == user.id;
      final saved = await repository.saveSettings(
        user,
        _settingsBody(revision, sosContent, draft),
        isCurrentSession: isCurrentSession,
      );
      if (sessionRevision != _revision || _userId != user.id) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
        );
      }
      contacts = saved.contacts;
      settingsUpdatedAt = saved.settingsUpdatedAt;
      notifyListeners();
    } finally {
      saving = false;
      notifyListeners();
    }
  }

  Map<String, dynamic> _settingsBody(
    DateTime? revision,
    String content,
    List<Map<String, dynamic>> draft,
  ) => {
    'settingsUpdatedAt': revision?.toUtc().toIso8601String(),
    'smsContent': content,
    'contacts': draft,
  };

  Future<int> autoAddSuggestedContacts(
    List<Map<String, dynamic>> draft, {
    String? expectedOwnerUserId,
  }) async {
    if (saving) {
      throw const AppFailure(
        FailureKind.conflict,
        'Contact settings are being saved. Please try again shortly.',
      );
    }
    final user = _session.currentUser;
    final operationRevision = _revision;
    if (user == null ||
        _userId != user.id ||
        (expectedOwnerUserId != null && expectedOwnerUserId != user.id)) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    final suggestions = _deviceContacts.familySuggestions(
      await _deviceContacts.readContacts(),
    );
    if (operationRevision != _revision ||
        _session.currentUser?.id != user.id ||
        _userId != user.id) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    final phones = draft
        .map((item) => item['phoneNumber']?.toString())
        .whereType<String>()
        .map(DeviceContactsService.normalizePhone)
        .whereType<String>()
        .toSet();
    final merged = draft
        .map((item) => Map<String, dynamic>.from(item))
        .toList();
    var added = 0;
    for (final suggestion in suggestions) {
      final name = suggestion.name.trim();
      final phone = DeviceContactsService.normalizePhone(suggestion.phone);
      if (name.isEmpty ||
          name.length > 150 ||
          phone == null ||
          !phones.add(phone)) {
        continue;
      }
      merged.add({
        'contactId': null,
        'contactName': name,
        'phoneNumber': phone,
        'smsEnabled': true,
        'callEnabled': false,
        'shareLocation': true,
        'priorityOrder': merged.length + 1,
      });
      added++;
    }
    if (added == 0) return 0;
    await save(merged, expectedOwnerUserId: user.id);
    return added;
  }

  void _onSessionChanged() {
    final user = _session.currentUser;
    final currentId = _session.hasAuthenticatedSession ? user?.id : null;
    if (currentId == _userId) return;
    ++_revision;
    _userId = null;
    contacts = const [];
    settingsUpdatedAt = null;
    saving = false;
    failure = null;
    state = ContactLoadState.idle;
    notifyListeners();
    if (currentId != null && user != null) unawaited(load(user));
  }

  @override
  void dispose() {
    _disposed = true;
    ++_revision;
    _session.removeListener(_onSessionChanged);
    super.dispose();
  }
}
