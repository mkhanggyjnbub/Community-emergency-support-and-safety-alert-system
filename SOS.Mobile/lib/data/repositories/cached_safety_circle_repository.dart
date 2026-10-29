import '../local/dao/safety_circle_cache_dao.dart';
import '../../models/safety_circle_model.dart';
import '../../models/app_failure.dart';
import 'safety_circle_repository.dart';

abstract interface class SafetyCircleDisplayCache {
  Future<SafetyCircleSnapshot?> readDisplayCache();
  Future<void> saveDisplayCache(
    SafetyCircleSnapshot snapshot,
    bool Function() isCurrent,
  );
  Future<void> invalidateDisplayCache();
  bool isFresh(DateTime? fetchedAt);
}

class CachedSafetyCircleRepository extends RemoteSafetyCircleRepository
    implements SafetyCircleDisplayCache {
  CachedSafetyCircleRepository(
    super.api,
    this._cache, {
    required this.currentOwner,
  });
  final SafetyCircleCacheDao _cache;
  final String? Function() currentOwner;

  @override
  Future<OwnSafetyCircle> getOwnCircle() async {
    final owner = currentOwner();
    final own = await super.getOwnCircle();
    if (owner == null || currentOwner() != owner)
      throw const BackgroundReadDeferred();
    if (own.owner.id != owner) {
      throw const AppFailure(
        FailureKind.server,
        'Safety Circle owner does not match the current session.',
      );
    }
    return own;
  }

  @override
  bool isFresh(DateTime? fetchedAt) =>
      fetchedAt != null &&
      DateTime.now().difference(fetchedAt) < const Duration(minutes: 2);

  @override
  Future<SafetyCircleSnapshot?> readDisplayCache() async {
    final owner = currentOwner();
    if (owner == null) return null;
    final snapshot = await _cache.read(owner);
    return currentOwner() == owner && snapshot?.own.owner.id == owner
        ? snapshot
        : null;
  }

  @override
  Future<void> saveDisplayCache(
    SafetyCircleSnapshot snapshot,
    bool Function() isCurrent,
  ) async {
    final owner = currentOwner();
    if (owner == null || snapshot.own.owner.id != owner) return;
    await _cache.write(
      owner,
      snapshot,
      () => isCurrent() && currentOwner() == owner,
    );
  }

  @override
  Future<void> invalidateDisplayCache() async {
    final owner = currentOwner();
    if (owner != null) await _cache.delete(owner);
  }

  Future<void> clearOwner(String owner) => _cache.delete(owner);
}
