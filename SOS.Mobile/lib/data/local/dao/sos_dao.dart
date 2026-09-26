import 'dart:convert';
import 'dart:math' as math;

import 'package:sqflite/sqflite.dart';

import '../../../models/sos_model.dart';
import '../../../utils/uuid_v7.dart';
import '../database.dart';
import '../tables/local_tables.dart';

class SosDao {
  const SosDao(this.database);

  final LocalDatabase database;

  Future<void> insertSosWithSyncQueue(SosModel sos) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc().toIso8601String();

    await db.transaction((transaction) async {
      await transaction.insert(
        LocalSosRequestTable.name,
        sos.toLocalMap(),
        conflictAlgorithm: ConflictAlgorithm.abort,
      );
      await transaction.insert(SyncQueueTable.name, {
        SyncQueueTable.syncId: UuidV7.generate(),
        SyncQueueTable.entityType: 'SOS_REQUEST',
        SyncQueueTable.entityId: sos.id,
        SyncQueueTable.operation: 'CREATE',
        SyncQueueTable.payloadJson: jsonEncode(sos.toApiJson()),
        SyncQueueTable.status: 'PENDING',
        SyncQueueTable.attemptCount: 0,
        SyncQueueTable.createdAt: DateTime.parse(now).millisecondsSinceEpoch,
      }, conflictAlgorithm: ConflictAlgorithm.abort);
    });
  }

  Future<List<SosModel>> getActiveRequests() async {
    final db = await database.instance;
    final rows = await db.query(
      LocalSosRequestTable.name,
      where: '${LocalSosRequestTable.lifecycleState} = ?',
      whereArgs: ['OPEN'],
      orderBy: '${LocalSosRequestTable.createdAt} DESC',
    );
    return rows.map(SosModel.fromLocalMap).toList(growable: false);
  }

  Future<SosModel?> getById(String id) async {
    final db = await database.instance;
    final rows = await db.query(
      LocalSosRequestTable.name,
      where: '${LocalSosRequestTable.localSosId} = ?',
      whereArgs: [id],
      limit: 1,
    );
    return rows.isEmpty ? null : SosModel.fromLocalMap(rows.first);
  }

  Future<String?> getLastSyncError(String sosId) async {
    final db = await database.instance;
    final rows = await db.query(
      SyncQueueTable.name,
      columns: [SyncQueueTable.lastErrorMessage],
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, 'CREATE'],
      limit: 1,
    );
    return rows.isEmpty
        ? null
        : rows.first[SyncQueueTable.lastErrorMessage] as String?;
  }

  Future<void> updateLocation({
    required String sosId,
    required double latitude,
    required double longitude,
    required double accuracy,
    required DateTime capturedAt,
  }) async {
    final db = await database.instance;
    await db.update(
      LocalSosRequestTable.name,
      {
        LocalSosRequestTable.latitude: latitude,
        LocalSosRequestTable.longitude: longitude,
        LocalSosRequestTable.accuracyMeters: accuracy,
        LocalSosRequestTable.locationCapturedAt: capturedAt
            .toUtc()
            .millisecondsSinceEpoch,
      },
      where: '${LocalSosRequestTable.localSosId} = ?',
      whereArgs: [sosId],
    );
  }

  Future<bool> claimCreateForSync(String sosId) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc();
    final staleBefore = now.subtract(const Duration(minutes: 1));
    final changed = await db.rawUpdate(
      '''
      UPDATE ${SyncQueueTable.name}
      SET status = 'SYNCING',
          last_attempt_at = ?
      WHERE entity_type = 'SOS_REQUEST'
        AND entity_id = ?
        AND operation = 'CREATE'
        AND (
          status = 'PENDING'
          OR (
            status = 'RETRY_WAIT'
            AND (next_attempt_at IS NULL OR next_attempt_at <= ?)
          )
          OR (
            status = 'SYNCING'
            AND last_attempt_at IS NOT NULL
            AND last_attempt_at <= ?
          )
        )
      ''',
      [
        now.millisecondsSinceEpoch,
        sosId,
        now.millisecondsSinceEpoch,
        staleBefore.millisecondsSinceEpoch,
      ],
    );
    return changed == 1;
  }

  Future<void> markAuthRequired(String sosId) async {
    final db = await database.instance;
    await db.update(
      SyncQueueTable.name,
      {
        SyncQueueTable.status: 'FAILED',
        SyncQueueTable.lastErrorCode: 'AUTH_REQUIRED',
        SyncQueueTable.lastErrorMessage:
            'Đăng nhập đúng tài khoản để tiếp tục đồng bộ.',
      },
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, 'CREATE'],
    );
  }

  Future<void> resumeAuthPausedForOwner(String ownerUserId) async {
    final db = await database.instance;
    await db.rawUpdate(
      '''
      UPDATE ${SyncQueueTable.name}
      SET status = 'PENDING',
          last_error_code = NULL,
          last_error_message = NULL
      WHERE status = 'FAILED'
        AND last_error_code = 'AUTH_REQUIRED'
        AND entity_type = 'SOS_REQUEST'
        AND entity_id IN (
          SELECT local_sos_id
          FROM ${LocalSosRequestTable.name}
          WHERE owner_user_id = ?
        )
      ''',
      [ownerUserId],
    );
  }

  Future<void> markSyncSuccess({
    required String sosId,
    required String serverSosId,
  }) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    await db.transaction((transaction) async {
      await transaction.update(
        LocalSosRequestTable.name,
        {LocalSosRequestTable.serverSosId: serverSosId},
        where: '${LocalSosRequestTable.localSosId} = ?',
        whereArgs: [sosId],
      );
      await transaction.update(
        SyncQueueTable.name,
        {
          SyncQueueTable.status: 'SUCCEEDED',
          SyncQueueTable.completedAt: now,
          SyncQueueTable.lastErrorCode: null,
          SyncQueueTable.lastErrorMessage: null,
        },
        where:
            '${SyncQueueTable.entityType} = ? AND '
            '${SyncQueueTable.entityId} = ? AND '
            '${SyncQueueTable.operation} = ?',
        whereArgs: ['SOS_REQUEST', sosId, 'CREATE'],
      );
    });
  }

  Future<void> markSyncRetry(String sosId, Object error) async {
    final db = await database.instance;
    final rows = await db.query(
      SyncQueueTable.name,
      columns: [SyncQueueTable.attemptCount],
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, 'CREATE'],
      limit: 1,
    );
    if (rows.isEmpty) return;

    final retryCount = (rows.first[SyncQueueTable.attemptCount]! as int) + 1;
    final exponent = math.min(retryCount - 1, 6);
    final now = DateTime.now().toUtc();
    final normalizedError = error
        .toString()
        .replaceAll(RegExp(r'\s+'), ' ')
        .trim();
    await db.update(
      SyncQueueTable.name,
      {
        SyncQueueTable.status: 'RETRY_WAIT',
        SyncQueueTable.attemptCount: retryCount,
        SyncQueueTable.nextAttemptAt: now
            .add(Duration(seconds: 5 * (1 << exponent)))
            .millisecondsSinceEpoch,
        SyncQueueTable.lastErrorCode: 'SYNC_ERROR',
        SyncQueueTable.lastErrorMessage: normalizedError.substring(
          0,
          math.min(normalizedError.length, 500),
        ),
      },
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, 'CREATE'],
    );
  }

  Future<List<String>> getReadySosIds() async {
    final db = await database.instance;
    final now = DateTime.now().toUtc();
    final staleBefore = now.subtract(const Duration(minutes: 1));
    final rows = await db.rawQuery(
      '''
      SELECT entity_id
      FROM sync_queue
      WHERE entity_type = 'SOS_REQUEST'
        AND operation = 'CREATE'
        AND (
          status = 'PENDING'
          OR (
            status = 'RETRY_WAIT'
            AND (next_attempt_at IS NULL OR next_attempt_at <= ?)
          )
          OR (
            status = 'SYNCING'
            AND last_attempt_at IS NOT NULL
            AND last_attempt_at <= ?
          )
        )
      ORDER BY created_at ASC
      ''',
      [now.millisecondsSinceEpoch, staleBefore.millisecondsSinceEpoch],
    );
    return rows
        .map((row) => row[SyncQueueTable.entityId]! as String)
        .toList(growable: false);
  }
}
