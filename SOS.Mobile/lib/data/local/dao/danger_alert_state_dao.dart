import '../../../models/danger_alert_acknowledgement.dart';
import '../../repositories/danger_alert_state_repository.dart';
import '../database.dart';
import '../tables/local_tables.dart';
import 'package:sqflite/sqflite.dart';

class DangerAlertStateDao implements DangerAlertStateRepository {
  const DangerAlertStateDao(this.database);

  final LocalDatabase database;

  @override
  Future<List<DangerAlertAcknowledgement>> getAcknowledgements(
    String ownerUserId,
  ) async {
    final db = await database.instance;
    final rows = await db.query(
      DangerAlertStateTable.name,
      where: '${DangerAlertStateTable.ownerUserId} = ?',
      whereArgs: [ownerUserId],
    );
    return rows
        .map(
          (row) => DangerAlertAcknowledgement(
            targetType: row[DangerAlertStateTable.targetType]! as String,
            targetId: row[DangerAlertStateTable.targetId]! as String,
            riskLevel: row[DangerAlertStateTable.riskLevel]! as String,
            acknowledgedAt: DateTime.fromMillisecondsSinceEpoch(
              row[DangerAlertStateTable.acknowledgedAt]! as int,
              isUtc: true,
            ),
          ),
        )
        .toList(growable: false);
  }

  @override
  Future<void> saveAcknowledgement(
    String ownerUserId,
    DangerAlertAcknowledgement acknowledgement,
  ) async {
    final db = await database.instance;
    await db.insert(DangerAlertStateTable.name, {
      DangerAlertStateTable.ownerUserId: ownerUserId,
      DangerAlertStateTable.targetType: acknowledgement.targetType,
      DangerAlertStateTable.targetId: acknowledgement.targetId,
      DangerAlertStateTable.riskLevel: acknowledgement.riskLevel,
      DangerAlertStateTable.acknowledgedAt:
          acknowledgement.acknowledgedAt.millisecondsSinceEpoch,
    }, conflictAlgorithm: ConflictAlgorithm.replace);
  }

  @override
  Future<void> removeAcknowledgement(
    String ownerUserId,
    String targetKey,
  ) async {
    final separator = targetKey.indexOf(':');
    if (separator <= 0 || separator == targetKey.length - 1) return;
    final db = await database.instance;
    await db.delete(
      DangerAlertStateTable.name,
      where:
          '${DangerAlertStateTable.ownerUserId} = ? AND '
          '${DangerAlertStateTable.targetType} = ? AND '
          '${DangerAlertStateTable.targetId} = ?',
      whereArgs: [
        ownerUserId,
        targetKey.substring(0, separator),
        targetKey.substring(separator + 1),
      ],
    );
  }
}
