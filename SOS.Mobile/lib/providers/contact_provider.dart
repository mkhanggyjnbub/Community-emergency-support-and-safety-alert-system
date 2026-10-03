import 'package:flutter/foundation.dart';

import '../data/repositories/contact_repository.dart';
import '../models/app_failure.dart';
import '../models/contact_model.dart';
import '../models/user_model.dart';
import 'session_provider.dart';

enum ContactLoadState { idle, loading, loaded, error }

class ContactProvider extends ChangeNotifier {
  ContactProvider(this._repository, this._session) {
    _session.addListener(_onSessionChanged);
  }

  final ContactRepository _repository;
  final SessionProvider _session;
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

  Future<void> save(List<Map<String, dynamic>> draft, String content) async {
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
      final saved = await (_repository as ContactSettingsRepository)
          .saveSettings(
            user,
            {
              'settingsUpdatedAt': revision.toUtc().toIso8601String(),
              'smsContent': content,
              'contacts': draft,
            },
            isCurrentSession: () =>
                _session.state == SessionState.authenticated &&
                _session.currentUser?.id == user.id,
          );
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
