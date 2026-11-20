import 'package:flutter/foundation.dart';

import '../data/repositories/contact_repository.dart';
import '../models/app_failure.dart';
import '../models/contact_model.dart';
import '../models/contact_settings.dart';
import '../models/user_model.dart';
import '../services/device_contacts_service.dart';
import 'session_provider.dart';

enum ContactLoadState { idle, loading, loaded, error }

enum ContactConflictResolution { fail, keepLocal }

class ContactProvider extends ChangeNotifier {
  ContactProvider(
    this._repository,
    this._session, {
    DeviceContactsService? deviceContacts,
  }) : _deviceContacts = deviceContacts ?? DeviceContactsService() {
    _session.addListener(_onSessionChanged);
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
  int _revision = 0;
  bool _disposed = false;

  @override
  void notifyListeners() {
    if (!_disposed) super.notifyListeners();
  }

  Future<void> load(UserModel user) async {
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
    ContactConflictResolution conflictResolution =
        ContactConflictResolution.fail,
  }) async {
    final user = _session.currentUser;
    final revision = settingsUpdatedAt;
    if (user == null) {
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
      var saveRevision = revision;
      ContactSettings saved;
      try {
        saved = await repository.saveSettings(
          user,
          _settingsBody(saveRevision, sosContent, draft),
          isCurrentSession: isCurrentSession,
        );
      } on AppFailure catch (error) {
        if (error.kind != FailureKind.conflict ||
            conflictResolution != ContactConflictResolution.keepLocal) {
          rethrow;
        }

        final latest = await repository.getSettings(
          user,
          isCurrentSession: isCurrentSession,
        );
        saveRevision = latest.settingsUpdatedAt;
        final latestIds = latest.contacts
            .map((contact) => contact.contactId)
            .toSet();
        final retryDraft = draft.map((item) {
          final copy = Map<String, dynamic>.from(item);
          final contactId = copy['contactId'];
          if (contactId is String && !latestIds.contains(contactId)) {
            // Another local edit removed this contact after the draft loaded.
            // Keeping the draft recreates it with a new local ID.
            copy['contactId'] = null;
          }
          return copy;
        }).toList();
        saved = await repository.saveSettings(
          user,
          _settingsBody(saveRevision, sosContent, retryDraft),
          isCurrentSession: isCurrentSession,
        );
      }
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
    List<Map<String, dynamic>> draft,
  ) async {
    if (saving) {
      throw const AppFailure(
        FailureKind.conflict,
        'Contact settings are being saved. Please try again shortly.',
      );
    }
    final suggestions = _deviceContacts.familySuggestions(
      await _deviceContacts.readContacts(),
    );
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
    await save(merged);
    return added;
  }

  void _onSessionChanged() {
    final currentId = _session.currentUser?.id;
    if (_userId == null || currentId == _userId) return;
    ++_revision;
    _userId = null;
    contacts = const [];
    settingsUpdatedAt = null;
    failure = null;
    state = ContactLoadState.idle;
    notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    ++_revision;
    _session.removeListener(_onSessionChanged);
    super.dispose();
  }
}
