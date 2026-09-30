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
      final loaded = await _repository.getContacts(
        user,
        isCurrentSession: () =>
            revision == _revision &&
            _session.state == SessionState.authenticated &&
            _session.currentUser?.id == user.id,
      );
      if (revision != _revision || _userId != user.id) return;
      contacts = loaded;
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

  void _onSessionChanged() {
    final currentId = _session.currentUser?.id;
    if (_userId == null || currentId == _userId) return;
    ++_revision;
    _userId = null;
    contacts = const [];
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
