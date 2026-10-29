import 'dart:convert';

import '../../../models/safety_circle_model.dart';
import '../database.dart';

/// Display metadata only. Never stores live coordinates or authorizes access.
class SafetyCircleCacheDao {
  const SafetyCircleCacheDao(this.database);
  final LocalDatabase database;

  Future<SafetyCircleSnapshot?> read(String owner) async {
    final db = await database.instance;
    final rows = await db.query(
      'safety_circle_snapshot_cache',
      where: 'viewer_user_id = ?',
      whereArgs: [owner],
    );
    if (rows.isEmpty) return null;
    final row = rows.single;
    Future<void> discardReadSnapshot() async {
      await db.delete(
        'safety_circle_snapshot_cache',
        where: 'viewer_user_id = ? AND fetched_at = ? AND snapshot_json = ?',
        whereArgs: [owner, row['fetched_at'], row['snapshot_json']],
      );
    }

    final fetched = DateTime.fromMillisecondsSinceEpoch(
      row['fetched_at'] as int,
      isUtc: true,
    );
    if (DateTime.now().difference(fetched) > const Duration(days: 7)) {
      await discardReadSnapshot();
      return null;
    }
    try {
      final json = jsonDecode(row['snapshot_json'] as String) as Map;
      return SafetyCircleSnapshot(
        OwnSafetyCircle.fromJson(Map<String, dynamic>.from(json['own'] as Map)),
        (json['memberships'] as List)
            .map(
              (value) => SafetyCircleMembership.fromJson(
                Map<String, dynamic>.from(value as Map),
              ),
            )
            .toList(),
        fetched,
      );
    } on FormatException {
      await discardReadSnapshot();
      return null;
    } on TypeError {
      await discardReadSnapshot();
      return null;
    }
  }

  Future<void> write(
    String owner,
    SafetyCircleSnapshot snapshot,
    bool Function() isCurrent,
  ) async {
    final payload = jsonEncode({
      'own': snapshot.own.toJson(),
      'memberships': snapshot.memberships.map((item) => item.toJson()).toList(),
    });
    // Keep large/unexpected snapshots in RAM only; never store image binaries.
    if (utf8.encode(payload).length > 512 * 1024) return;
    final db = await database.instance;
    await db.transaction((tx) async {
      if (!isCurrent()) return;
      final values = {
        'viewer_user_id': owner,
        'snapshot_json': payload,
        'fetched_at': snapshot.fetchedAt.millisecondsSinceEpoch,
      };
      final count = await tx.update(
        'safety_circle_snapshot_cache',
        values,
        where: 'viewer_user_id = ?',
        whereArgs: [owner],
      );
      if (count == 0) await tx.insert('safety_circle_snapshot_cache', values);
      await tx.delete(
        'safety_circle_snapshot_cache',
        where: 'fetched_at < ?',
        whereArgs: [
          DateTime.now()
              .subtract(const Duration(days: 7))
              .millisecondsSinceEpoch,
        ],
      );
      // Bound retained accounts as well as payload size.
      await tx.rawDelete(
        'DELETE FROM safety_circle_snapshot_cache WHERE '
        'viewer_user_id NOT IN (SELECT viewer_user_id FROM '
        'safety_circle_snapshot_cache ORDER BY fetched_at DESC LIMIT 3)',
      );
    });
  }

  Future<void> delete(String owner) async {
    final db = await database.instance;
    await db.delete(
      'safety_circle_snapshot_cache',
      where: 'viewer_user_id = ?',
      whereArgs: [owner],
    );
  }
}
