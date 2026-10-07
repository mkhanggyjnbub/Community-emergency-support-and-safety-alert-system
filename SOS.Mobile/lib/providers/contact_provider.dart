import 'package:flutter/foundation.dart';

import '../data/repositories/contact_repository.dart';
import '../models/app_failure.dart';
import '../models/contact_model.dart';
import '../models/contact_settings.dart';
import '../models/user_model.dart';
import '../services/emergency_communication_service.dart';
import 'session_provider.dart';

enum ContactLoadState { idle, loading, loaded, error }

enum ContactConflictResolution { fail, keepLocal }

class ContactProvider extends ChangeNotifier {
  ContactProvider(this._repository, this._session, [this._communication]) {
    _session.addListener(_onSessionChanged);
  }

  final ContactRepository _repository;
  final SessionProvider _session;
  final EmergencyCommunicationGateway? _communication;
  ContactLoadState state = ContactLoadState.idle;
  List<ContactModel> contacts = const [];
  String smsContent = '';
  DateTime? settingsUpdatedAt;
  bool saving = false;
  AppFailure? failure;
  String? _userId;
  int _revision = 0;

  Future<void> load(UserModel user) async {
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
          _session.state == SessionState.authenticated &&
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
      smsContent = loaded?.smsContent ?? user.contentTemplate;
      settingsUpdatedAt = loaded?.settingsUpdatedAt;
      if (loaded?.settingsUpdatedAt != null) {
        await _session.applyContactSmsContent(
          user.id,
          loaded!.smsContent,
          loaded.settingsUpdatedAt!,
        );
      }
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
    List<Map<String, dynamic>> draft,
    String content, {
    ContactConflictResolution conflictResolution =
        ContactConflictResolution.fail,
  }) async {
    final user = _session.currentUser;
    final revision = settingsUpdatedAt;
    final sessionRevision = _revision;
    if (user == null) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Vui lòng đăng nhập lại.',
      );
    }
    if (revision == null) {
      throw const AppFailure(
        FailureKind.network,
        'Cần kết nối mạng và tải lại cài đặt trước khi lưu.',
      );
    }
    if (saving) return;
    if (_repository is! ContactSettingsRepository) {
      throw const AppFailure(
        FailureKind.server,
        'Không thể lưu cài đặt liên hệ.',
      );
    }
    saving = true;
    notifyListeners();
    try {
      final needsSms = draft.any((item) => item['smsEnabled'] == true);
      final needsCall = draft.any((item) => item['callEnabled'] == true);
      final communication = _communication;
      if (communication != null && (needsSms || needsCall)) {
        final permissions = await communication.requestPermissions(
          sms: needsSms,
          call: needsCall,
        );
        if (!permissions.supported) {
          throw const AppFailure(
            FailureKind.validation,
            'Tự động SMS và gọi chỉ hỗ trợ trên Android.',
          );
        }
        if (needsSms && !permissions.smsGranted) {
          throw const AppFailure(
            FailureKind.validation,
            'Bạn cần cấp quyền gửi SMS trước khi bật tự động SMS.',
          );
        }
        if (needsCall && !permissions.callGranted) {
          throw const AppFailure(
            FailureKind.validation,
            'Bạn cần cấp quyền gọi điện trước khi bật tự động gọi.',
          );
        }
      }
      final repository = _repository as ContactSettingsRepository;
      bool isCurrentSession() =>
          _session.state == SessionState.authenticated &&
          _session.currentUser?.id == user.id;
      var saveRevision = revision;
      ContactSettings saved;
      try {
        saved = await repository.saveSettings(
          user,
          _settingsBody(saveRevision, content, draft),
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
        final latestRevision = latest.settingsUpdatedAt;
        if (latestRevision == null) {
          throw const AppFailure(
            FailureKind.network,
            'Cần kết nối mạng để xử lý xung đột cài đặt.',
          );
        }
        saveRevision = latestRevision;
        final latestIds = latest.contacts
            .map((contact) => contact.contactId)
            .toSet();
        final retryDraft = draft.map((item) {
          final copy = Map<String, dynamic>.from(item);
          final contactId = copy['contactId'];
          if (contactId is String && !latestIds.contains(contactId)) {
            // The server deleted this contact after the draft was loaded.
            // Keeping the local version recreates it instead of updating a
            // server row that no longer exists.
            copy['contactId'] = null;
          }
          return copy;
        }).toList();
        saved = await repository.saveSettings(
          user,
          _settingsBody(saveRevision, content, retryDraft),
          isCurrentSession: isCurrentSession,
        );
      }
      if (sessionRevision != _revision || _userId != user.id) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Vui lòng đăng nhập lại.',
        );
      }
      contacts = saved.contacts;
      smsContent = saved.smsContent;
      settingsUpdatedAt = saved.settingsUpdatedAt;
      await _session.applyContactSmsContent(
        user.id,
        saved.smsContent,
        saved.settingsUpdatedAt!,
      );
    } finally {
      saving = false;
      notifyListeners();
    }
  }

  Map<String, dynamic> _settingsBody(
    DateTime revision,
    String content,
    List<Map<String, dynamic>> draft,
  ) => {
    'settingsUpdatedAt': revision.toUtc().toIso8601String(),
    'smsContent': content,
    'contacts': draft,
  };

  void _onSessionChanged() {
    final currentId = _session.currentUser?.id;
    if (_userId == null || currentId == _userId) return;
    ++_revision;
    _userId = null;
    contacts = const [];
    smsContent = '';
    settingsUpdatedAt = null;
    failure = null;
    state = ContactLoadState.idle;
    notifyListeners();
  }

  @override
  void dispose() {
    _session.removeListener(_onSessionChanged);
    super.dispose();
  }
}
