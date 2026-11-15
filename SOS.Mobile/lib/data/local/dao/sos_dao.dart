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

  Future<List<SosModel>> getActiveRequests(String ownerUserId) async {
    final db = await database.instance;
    final rows = await db.query(
      LocalSosRequestTable.name,
      where:
          '${LocalSosRequestTable.lifecycleState} = ? AND '
          '${LocalSosRequestTable.ownerUserId} = ?',
      whereArgs: ['OPEN', ownerUserId],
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
          '${SyncQueueTable.lastErrorMessage} IS NOT NULL',
      whereArgs: ['SOS_REQUEST', sosId],
      orderBy: '${SyncQueueTable.createdAt} DESC',
      limit: 1,
    );
    return rows.isEmpty
        ? null
        : rows.first[SyncQueueTable.lastErrorMessage] as String?;
  }

  Future<bool> hasPermanentFailure(String sosId) async {
    final db = await database.instance;
    final count = Sqflite.firstIntValue(
      await db.rawQuery(
        '''SELECT COUNT(*) FROM ${SyncQueueTable.name}
           WHERE entity_type = 'SOS_REQUEST'
             AND entity_id = ?
             AND status = 'FAILED'
             AND last_error_code = 'PERMANENT_ERROR' ''',
        [sosId],
      ),
    );
    return (count ?? 0) > 0;
  }

  Future<bool> hasRetryablePendingRequests(String ownerUserId) async {
    final db = await database.instance;
    final count = Sqflite.firstIntValue(
      await db.rawQuery(
        '''SELECT COUNT(*) FROM ${SyncQueueTable.name}
           WHERE entity_type = 'SOS_REQUEST'
             AND status IN ('PENDING', 'RETRY_WAIT', 'SYNCING')
             AND entity_id IN (
               SELECT local_sos_id
               FROM ${LocalSosRequestTable.name}
               WHERE owner_user_id = ?
             ) ''',
        [ownerUserId],
      ),
    );
    return (count ?? 0) > 0;
  }

  Future<void> enqueueClose(
    String sosId,
    DateTime closedAt, {
    String reasonCode = 'safe',
    String? reasonDetail,
  }) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    await db.transaction((transaction) async {
      final updated = await transaction.update(
        LocalSosRequestTable.name,
        {LocalSosRequestTable.lifecycleState: 'CLOSED'},
        where: '${LocalSosRequestTable.localSosId} = ?',
        whereArgs: [sosId],
      );
      if (updated != 1) {
        throw StateError('The active SOS request no longer exists.');
      }
      await transaction.insert(SyncQueueTable.name, {
        SyncQueueTable.syncId: UuidV7.generate(),
        SyncQueueTable.entityType: 'SOS_REQUEST',
        SyncQueueTable.entityId: sosId,
        SyncQueueTable.operation: 'UPDATE',
        SyncQueueTable.payloadJson: jsonEncode({
          'closedAt': closedAt.toUtc().toIso8601String(),
          'reasonCode': reasonCode,
          'reasonDetail': ?reasonDetail,
        }),
        SyncQueueTable.status: 'PENDING',
        SyncQueueTable.attemptCount: 0,
        SyncQueueTable.createdAt: now,
      });
    });
  }

  Future<void> markCompletedByServer(String sosId) async {
    final db = await database.instance;
    await db.update(
      LocalSosRequestTable.name,
      {LocalSosRequestTable.lifecycleState: 'CLOSED'},
      where:
          '${LocalSosRequestTable.localSosId} = ? OR '
          '${LocalSosRequestTable.serverSosId} = ?',
      whereArgs: [sosId, sosId],
    );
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
    return _claimForSync(sosId, 'CREATE');
  }

  Future<bool> claimCloseForSync(String sosId) async {
    return _claimForSync(sosId, 'UPDATE');
  }

  Future<bool> _claimForSync(String sosId, String operation) async {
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
        AND operation = ?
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
        operation,
        now.millisecondsSinceEpoch,
        staleBefore.millisecondsSinceEpoch,
      ],
    );
    return changed == 1;
  }

  Future<void> markAuthRequired(
    String sosId, {
    String operation = 'CREATE',
  }) async {
    final db = await database.instance;
    await db.update(
      SyncQueueTable.name,
      {
        SyncQueueTable.status: 'FAILED',
        SyncQueueTable.lastErrorCode: 'AUTH_REQUIRED',
        SyncQueueTable.lastErrorMessage:
            'Sign in to the account that owns these records to continue syncing.',
      },
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, operation],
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
    await _markSyncFailure(sosId, 'CREATE', error, retryable: true);
  }

  Future<void> markCloseSyncRetry(String sosId, Object error) async {
    await _markSyncFailure(sosId, 'UPDATE', error, retryable: true);
  }

  Future<void> markSyncPermanentFailure(
    String sosId,
    String operation,
    Object error, {
    String errorCode = 'PERMANENT_ERROR',
  }) async {
    await _markSyncFailure(
      sosId,
      operation,
      error,
      retryable: false,
      errorCode: errorCode,
    );
  }

  Future<void> _markSyncFailure(
    String sosId,
    String operation,
    Object error, {
    required bool retryable,
    String errorCode = 'SYNC_ERROR',
  }) async {
    final db = await database.instance;
    final rows = await db.query(
      SyncQueueTable.name,
      columns: [SyncQueueTable.attemptCount],
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, operation],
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
        SyncQueueTable.status: retryable ? 'RETRY_WAIT' : 'FAILED',
        SyncQueueTable.attemptCount: retryCount,
        SyncQueueTable.nextAttemptAt: retryable
            ? now
                  .add(Duration(seconds: 5 * (1 << exponent)))
                  .millisecondsSinceEpoch
            : null,
        SyncQueueTable.lastErrorCode: errorCode,
        SyncQueueTable.lastErrorMessage: normalizedError.substring(
          0,
          math.min(normalizedError.length, 500),
        ),
      },
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, operation],
    );
  }

  Future<void> markCloseSyncSuccess(String sosId) async {
    final db = await database.instance;
    await db.update(
      SyncQueueTable.name,
      {
        SyncQueueTable.status: 'SUCCEEDED',
        SyncQueueTable.completedAt: DateTime.now()
            .toUtc()
            .millisecondsSinceEpoch,
        SyncQueueTable.lastErrorCode: null,
        SyncQueueTable.lastErrorMessage: null,
      },
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.operation} = ?',
      whereArgs: ['SOS_REQUEST', sosId, 'UPDATE'],
    );
  }

  Future<List<String>> getReadySosIds(String ownerUserId) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc();
    final staleBefore = now.subtract(const Duration(minutes: 1));
    final rows = await db.rawQuery(
      '''
      SELECT entity_id
      FROM sync_queue
      WHERE entity_type = 'SOS_REQUEST'
        AND operation = 'CREATE'
        AND entity_id IN (
          SELECT local_sos_id
          FROM ${LocalSosRequestTable.name}
          WHERE owner_user_id = ?
        )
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
      [
        ownerUserId,
        now.millisecondsSinceEpoch,
        staleBefore.millisecondsSinceEpoch,
      ],
    );
    return rows
        .map((row) => row[SyncQueueTable.entityId]! as String)
        .toList(growable: false);
  }

  Future<List<SosCloseQueueItem>> getReadySosCloses(String ownerUserId) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc();
    final staleBefore = now.subtract(const Duration(minutes: 1));
    final rows = await db.rawQuery(
      '''
      SELECT entity_id, payload_json
      FROM sync_queue
      WHERE entity_type = 'SOS_REQUEST'
        AND operation = 'UPDATE'
        AND entity_id IN (
          SELECT local_sos_id
          FROM ${LocalSosRequestTable.name}
          WHERE owner_user_id = ?
        )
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
      [
        ownerUserId,
        now.millisecondsSinceEpoch,
        staleBefore.millisecondsSinceEpoch,
      ],
    );
    return rows
        .map((row) {
          final payload = jsonDecode(
            row[SyncQueueTable.payloadJson]! as String,
          );
          if (payload is! Map || payload['closedAt'] is! String) {
            throw const FormatException('Invalid SOS close queue payload.');
          }
          return SosCloseQueueItem(
            sosId: row[SyncQueueTable.entityId]! as String,
            closedAt: DateTime.parse(payload['closedAt']! as String).toUtc(),
            reasonCode: payload['reasonCode'] as String? ?? 'safe',
            reasonDetail: payload['reasonDetail'] as String?,
          );
        })
        .toList(growable: false);
  }
}

class SosCloseQueueItem {
  const SosCloseQueueItem({
    required this.sosId,
    required this.closedAt,
    this.reasonCode = 'safe',
    this.reasonDetail,
  });

  final String sosId;
  final DateTime closedAt;
  final String reasonCode;
  final String? reasonDetail;
}
