import 'package:flutter/foundation.dart';

import '../data/repositories/contact_repository.dart';
import '../models/app_failure.dart';
import '../models/contact_model.dart';
import '../models/user_model.dart';
import 'session_provider.dart';

enum ContactManagementState { idle, loading, loaded, error }

class ContactManagementProvider extends ChangeNotifier {
  ContactManagementProvider(this._repository, this._session) {
    _session.addListener(_onSessionChanged);
  }

  final ContactManagementRepository _repository;
  final SessionProvider _session;
  ContactManagementState state = ContactManagementState.idle;
  List<ContactModel> contacts = const [];
  AppFailure? failure;
  bool busy = false;
  int _revision = 0;
  String? _ownerId;
  bool _disposed = false;

  @override
  void notifyListeners() {
    if (!_disposed) super.notifyListeners();
  }

  bool _isCurrent(UserModel user, int revision) =>
      !_disposed &&
      _revision == revision &&
      _session.state == SessionState.authenticated &&
      _session.currentUser?.id == user.id;

  Future<void> load(UserModel user) async {
    _ownerId = user.id;
    final revision = ++_revision;
    state = ContactManagementState.loading;
    failure = null;
    notifyListeners();
    try {
      final loaded = await _repository.getContacts(
        user,
        isCurrentSession: () => _isCurrent(user, revision),
      );
      if (!_isCurrent(user, revision)) return;
      contacts = loaded;
      state = ContactManagementState.loaded;
    } on AppFailure catch (error) {
      if (!_isCurrent(user, revision)) return;
      failure = error;
      state = ContactManagementState.error;
    } catch (_) {
      if (!_isCurrent(user, revision)) return;
      failure = const AppFailure(FailureKind.server, 'Không thể tải liên hệ.');
      state = ContactManagementState.error;
    } finally {
      if (_isCurrent(user, revision)) notifyListeners();
    }
  }

  Future<void> create(String name, String phone) async => _change(
    (user, current) =>
        _repository.createContact(user, name, phone, isCurrentSession: current),
    (result) => contacts = [...contacts, result as ContactModel],
  );

  Future<void> update(String id, String name, String phone) async => _change(
    (user, current) => _repository.updateContact(
      user,
      id,
      name,
      phone,
      isCurrentSession: current,
    ),
    (result) => contacts = contacts
        .map((item) => item.contactId == id ? result as ContactModel : item)
        .toList(),
  );

  Future<void> delete(String id) async => _change((user, current) async {
    await _repository.deleteContact(user, id, isCurrentSession: current);
    return null;
  }, (_) => contacts = contacts.where((item) => item.contactId != id).toList());

  Future<void> _change(
    Future<Object?> Function(UserModel, bool Function()) operation,
    void Function(Object?) apply,
  ) async {
    final user = _session.currentUser;
    if (user == null || busy) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Vui lòng đăng nhập lại.',
      );
    }
    final revision = _revision;
    busy = true;
    notifyListeners();
    try {
      final result = await operation(user, () => _isCurrent(user, revision));
      if (!_isCurrent(user, revision)) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Vui lòng đăng nhập lại.',
        );
      }
      final saved = await _repository.getContacts(
        user,
        isCurrentSession: () => _isCurrent(user, revision),
      );
      if (!_isCurrent(user, revision)) return;
      apply(result);
      contacts = saved;
      state = ContactManagementState.loaded;
    } finally {
      busy = false;
      notifyListeners();
    }
  }

  void _onSessionChanged() {
    if (_ownerId == null || _ownerId == _session.currentUser?.id) return;
    ++_revision;
    _ownerId = null;
    contacts = const [];
    state = ContactManagementState.idle;
    failure = null;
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
