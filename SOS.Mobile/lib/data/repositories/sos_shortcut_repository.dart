import '../../models/sos_shortcut_model.dart';
import '../../models/user_model.dart';
import '../local/dao/sos_shortcut_dao.dart';

abstract interface class SosShortcutRepository {
  Future<List<SosShortcutItem?>?> getByOwner(String ownerUserId);

  Future<void> saveForOwner(UserModel owner, List<SosShortcutItem?> shortcuts);
}

class LocalSosShortcutRepository implements SosShortcutRepository {
  const LocalSosShortcutRepository(this._dao);

  final SosShortcutDao _dao;

  @override
  Future<List<SosShortcutItem?>?> getByOwner(String ownerUserId) =>
      _dao.getByOwner(ownerUserId);

  @override
  Future<void> saveForOwner(
    UserModel owner,
    List<SosShortcutItem?> shortcuts,
  ) => _dao.replaceForOwner(owner, shortcuts);
}
