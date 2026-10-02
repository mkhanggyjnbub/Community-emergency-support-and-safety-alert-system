import 'dart:math' as math;

import 'package:sqflite/sqflite.dart';

import '../../../models/evidence_draft.dart';
import '../../../models/evidence_model.dart';
import '../../../utils/uuid_v7.dart';
import '../database.dart';
import '../tables/local_tables.dart';

class EvidenceDao {
  const EvidenceDao(this.database);

  final LocalDatabase database;

  Future<EvidenceModel> enqueue({
    required String localEvidenceId,
    required String ownerUserId,
    required EvidenceDraft draft,
    required List<EvidenceAttachmentModel> attachments,
  }) async {
    final db = await database.instance;
    final localId = localEvidenceId;
    final groupId = draft.initial?.evidenceGroupId ?? localId;
    final now = DateTime.now().toUtc();
    final operation = draft.initial == null ? 'CREATE' : 'UPDATE';
    final model = EvidenceModel(
      evidenceId: localId,
      evidenceGroupId: groupId,
      versionNumber: (draft.initial?.versionNumber ?? 0) + 1,
      versionStatus: 'ACTIVE',
      sosRequestId: draft.initial?.sosRequestId ?? draft.sosRequestId,
      sourceType: draft.initial?.sourceType ?? draft.sourceType,
      evidenceTitle: draft.title.trim(),
      description: draft.description?.trim().isEmpty == true
          ? null
          : draft.description?.trim(),
      attachments: attachments,
      createdAt: now,
      localEvidenceId: localId,
      syncStatus: 'PENDING',
    );

    await db.transaction((transaction) async {
      await transaction.insert(
        LocalEvidenceTable.name,
        _toRow(
          ownerUserId,
          model,
          operation: operation,
          localSosId: draft.localSosId,
        ),
        conflictAlgorithm: ConflictAlgorithm.abort,
      );
      await _insertAttachments(transaction, localId, attachments);
      await transaction.insert(SyncQueueTable.name, {
        SyncQueueTable.syncId: UuidV7.generate(),
        SyncQueueTable.entityType: 'EVIDENCE',
        SyncQueueTable.entityId: localId,
        SyncQueueTable.operation: operation,
        SyncQueueTable.status: 'PENDING',
        SyncQueueTable.attemptCount: 0,
        SyncQueueTable.createdAt: now.millisecondsSinceEpoch,
      }, conflictAlgorithm: ConflictAlgorithm.abort);
    });
    return model;
  }

  Future<List<String>> cacheServerItems(
    String ownerUserId,
    Iterable<EvidenceModel> items,
  ) async {
    final db = await database.instance;
    final serverItems = items.toList(growable: false);
    final serverGroupIds = serverItems
        .map((item) => item.evidenceGroupId)
        .toSet();
    final completedRows = await db.rawQuery(
      '''
      SELECT attachment.${LocalEvidenceAttachmentTable.localFilePath} AS local_file_path,
             evidence.${LocalEvidenceTable.evidenceGroupId} AS evidence_group_id
      FROM ${LocalEvidenceTable.name} evidence
      INNER JOIN ${SyncQueueTable.name} queue
        ON queue.${SyncQueueTable.entityId} = evidence.${LocalEvidenceTable.localEvidenceId}
       AND queue.${SyncQueueTable.entityType} = 'EVIDENCE'
      INNER JOIN ${LocalEvidenceAttachmentTable.name} attachment
        ON attachment.${LocalEvidenceAttachmentTable.localEvidenceId} = evidence.${LocalEvidenceTable.localEvidenceId}
      WHERE evidence.${LocalEvidenceTable.ownerUserId} = ?
        AND queue.${SyncQueueTable.status} = 'SUCCEEDED'
      ''',
      [ownerUserId],
    );
    await db.transaction((transaction) async {
      for (final item in serverItems) {
        await transaction.delete(
          LocalEvidenceTable.name,
          where:
              '${LocalEvidenceTable.ownerUserId} = ? AND '
              '${LocalEvidenceTable.evidenceGroupId} = ? AND ('
              '${LocalEvidenceTable.syncStatus} = ? OR '
              '${LocalEvidenceTable.localEvidenceId} IN ('
              'SELECT ${SyncQueueTable.entityId} FROM ${SyncQueueTable.name} '
              'WHERE ${SyncQueueTable.entityType} = ? AND '
              '${SyncQueueTable.status} = ?))',
          whereArgs: [
            ownerUserId,
            item.evidenceGroupId,
            'SYNCED',
            'EVIDENCE',
            'SUCCEEDED',
          ],
        );
        final localId = item.localEvidenceId ?? item.evidenceId;
        await transaction.insert(
          LocalEvidenceTable.name,
          _toRow(ownerUserId, item, operation: 'CACHE'),
          conflictAlgorithm: ConflictAlgorithm.replace,
        );
        await _insertAttachments(transaction, localId, item.attachments);
      }
    });
    return completedRows
        .where(
          (row) =>
              serverGroupIds.contains(row[LocalEvidenceTable.evidenceGroupId]),
        )
        .map((row) => row['local_file_path'])
        .whereType<String>()
        .toList(growable: false);
  }

  Future<List<EvidenceModel>> getVisible(String ownerUserId) async {
    final db = await database.instance;
    final rows = await db.query(
      LocalEvidenceTable.name,
      where: '${LocalEvidenceTable.ownerUserId} = ?',
      whereArgs: [ownerUserId],
      orderBy:
          "CASE ${LocalEvidenceTable.syncStatus} WHEN 'SYNCED' THEN 1 ELSE 0 END, "
          '${LocalEvidenceTable.createdAt} DESC',
    );
    final attachments = await _attachmentsByEvidenceIds(
      db,
      rows.map((row) => row[LocalEvidenceTable.localEvidenceId]! as String),
    );
    final byGroup = <String, EvidenceModel>{};
    for (final row in rows) {
      final localId = row[LocalEvidenceTable.localEvidenceId]! as String;
      final model = _fromRow(row, attachments[localId] ?? const []);
      byGroup.putIfAbsent(model.evidenceGroupId, () => model);
    }
    return byGroup.values.toList(growable: false);
  }

  Future<List<PendingEvidenceRecord>> getReadyPending(
    String ownerUserId, {
    bool force = false,
  }) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc();
    final staleBefore = now.subtract(const Duration(minutes: 1));
    final rows = await db.rawQuery(
      '''
      SELECT evidence.*
      FROM ${LocalEvidenceTable.name} evidence
      INNER JOIN ${SyncQueueTable.name} queue
        ON queue.entity_id = evidence.local_evidence_id
       AND queue.entity_type = 'EVIDENCE'
      WHERE evidence.owner_user_id = ?
        AND (
          queue.status = 'PENDING'
          OR (queue.status = 'RETRY_WAIT' AND
              (? = 1 OR queue.next_attempt_at IS NULL OR queue.next_attempt_at <= ?))
          OR (queue.status = 'SYNCING' AND
              (? = 1 OR queue.last_attempt_at IS NULL OR queue.last_attempt_at <= ?))
        )
      ORDER BY queue.created_at ASC
      ''',
      [
        ownerUserId,
        force ? 1 : 0,
        now.millisecondsSinceEpoch,
        force ? 1 : 0,
        staleBefore.millisecondsSinceEpoch,
      ],
    );
    final attachments = await _attachmentsByEvidenceIds(
      db,
      rows.map((row) => row[LocalEvidenceTable.localEvidenceId]! as String),
    );
    return rows
        .map((row) {
          final localId = row[LocalEvidenceTable.localEvidenceId]! as String;
          return _pendingFromRow(row, attachments[localId] ?? const []);
        })
        .toList(growable: false);
  }

  Future<bool> claim(String localEvidenceId) async {
    final db = await database.instance;
    final changed = await db.update(
      SyncQueueTable.name,
      {
        SyncQueueTable.status: 'SYNCING',
        SyncQueueTable.lastAttemptAt: DateTime.now()
            .toUtc()
            .millisecondsSinceEpoch,
      },
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ? AND '
          '${SyncQueueTable.status} IN (?, ?, ?)',
      whereArgs: [
        'EVIDENCE',
        localEvidenceId,
        'PENDING',
        'RETRY_WAIT',
        'SYNCING',
      ],
    );
    if (changed == 1) {
      await db.update(
        LocalEvidenceTable.name,
        {LocalEvidenceTable.syncStatus: 'UPLOADING'},
        where: '${LocalEvidenceTable.localEvidenceId} = ?',
        whereArgs: [localEvidenceId],
      );
    }
    return changed == 1;
  }

  Future<void> markSuccess(
    String ownerUserId,
    String localEvidenceId,
    EvidenceModel serverModel,
  ) async {
    final db = await database.instance;
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    await db.transaction((transaction) async {
      await transaction.delete(
        LocalEvidenceTable.name,
        where:
            '${LocalEvidenceTable.ownerUserId} = ? AND '
            '(${LocalEvidenceTable.evidenceGroupId} = ? OR '
            '${LocalEvidenceTable.localEvidenceId} = ?)',
        whereArgs: [ownerUserId, serverModel.evidenceGroupId, localEvidenceId],
      );
      await transaction.insert(
        LocalEvidenceTable.name,
        _toRow(ownerUserId, serverModel, operation: 'CACHE'),
        conflictAlgorithm: ConflictAlgorithm.replace,
      );
      await _insertAttachments(
        transaction,
        serverModel.localEvidenceId ?? serverModel.evidenceId,
        serverModel.attachments,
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
            '${SyncQueueTable.entityId} = ?',
        whereArgs: ['EVIDENCE', localEvidenceId],
      );
    });
  }

  Future<void> markRetry(String localEvidenceId, Object error) async {
    final db = await database.instance;
    final rows = await db.query(
      SyncQueueTable.name,
      columns: [SyncQueueTable.attemptCount],
      where:
          '${SyncQueueTable.entityType} = ? AND '
          '${SyncQueueTable.entityId} = ?',
      whereArgs: ['EVIDENCE', localEvidenceId],
      limit: 1,
    );
    if (rows.isEmpty) return;
    final attempts = (rows.first[SyncQueueTable.attemptCount]! as int) + 1;
    final now = DateTime.now().toUtc();
    final message = error.toString().replaceAll(RegExp(r'\s+'), ' ').trim();
    final truncated = message.substring(0, math.min(message.length, 500));
    await db.transaction((transaction) async {
      await transaction.update(
        SyncQueueTable.name,
        {
          SyncQueueTable.status: 'RETRY_WAIT',
          SyncQueueTable.attemptCount: attempts,
          SyncQueueTable.nextAttemptAt: now
              .add(Duration(seconds: 5 * (1 << math.min(attempts - 1, 6))))
              .millisecondsSinceEpoch,
          SyncQueueTable.lastErrorCode: 'SYNC_ERROR',
          SyncQueueTable.lastErrorMessage: truncated,
        },
        where:
            '${SyncQueueTable.entityType} = ? AND '
            '${SyncQueueTable.entityId} = ?',
        whereArgs: ['EVIDENCE', localEvidenceId],
      );
      await transaction.update(
        LocalEvidenceTable.name,
        {
          LocalEvidenceTable.syncStatus: 'PENDING',
          LocalEvidenceTable.lastError: truncated,
        },
        where: '${LocalEvidenceTable.localEvidenceId} = ?',
        whereArgs: [localEvidenceId],
      );
    });
  }

  Future<void> markPermanentFailure(
    String localEvidenceId,
    Object error,
  ) async {
    final db = await database.instance;
    final message = error.toString().replaceAll(RegExp(r'\s+'), ' ').trim();
    final truncated = message.substring(0, math.min(message.length, 500));
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    await db.transaction((transaction) async {
      await transaction.update(
        SyncQueueTable.name,
        {
          SyncQueueTable.status: 'FAILED',
          SyncQueueTable.completedAt: now,
          SyncQueueTable.nextAttemptAt: null,
          SyncQueueTable.lastErrorCode: 'PERMANENT_ERROR',
          SyncQueueTable.lastErrorMessage: truncated,
        },
        where:
            '${SyncQueueTable.entityType} = ? AND '
            '${SyncQueueTable.entityId} = ?',
        whereArgs: ['EVIDENCE', localEvidenceId],
      );
      await transaction.update(
        LocalEvidenceTable.name,
        {
          LocalEvidenceTable.syncStatus: 'FAILED',
          LocalEvidenceTable.lastError: truncated,
        },
        where: '${LocalEvidenceTable.localEvidenceId} = ?',
        whereArgs: [localEvidenceId],
      );
    });
  }

  Future<void> removeGroup(String ownerUserId, String groupId) async {
    final db = await database.instance;
    await db.delete(
      LocalEvidenceTable.name,
      where:
          '${LocalEvidenceTable.ownerUserId} = ? AND '
          '${LocalEvidenceTable.evidenceGroupId} = ?',
      whereArgs: [ownerUserId, groupId],
    );
  }

  Future<List<String>> discardLocalEvidence(
    String ownerUserId,
    String localEvidenceId,
  ) async {
    final db = await database.instance;
    final attachments = await db.query(
      LocalEvidenceAttachmentTable.name,
      columns: [LocalEvidenceAttachmentTable.localFilePath],
      where: '${LocalEvidenceAttachmentTable.localEvidenceId} = ?',
      whereArgs: [localEvidenceId],
    );
    await db.transaction((transaction) async {
      await transaction.delete(
        SyncQueueTable.name,
        where:
            '${SyncQueueTable.entityType} = ? AND '
            '${SyncQueueTable.entityId} = ?',
        whereArgs: ['EVIDENCE', localEvidenceId],
      );
      await transaction.delete(
        LocalEvidenceTable.name,
        where:
            '${LocalEvidenceTable.ownerUserId} = ? AND '
            '${LocalEvidenceTable.localEvidenceId} = ?',
        whereArgs: [ownerUserId, localEvidenceId],
      );
    });
    return attachments
        .map((row) => row[LocalEvidenceAttachmentTable.localFilePath])
        .whereType<String>()
        .toList(growable: false);
  }

  Map<String, Object?> _toRow(
    String ownerUserId,
    EvidenceModel model, {
    required String operation,
    String? localSosId,
  }) {
    final primary = model.primaryAttachment;
    return {
      LocalEvidenceTable.localEvidenceId:
          model.localEvidenceId ?? model.evidenceId,
      LocalEvidenceTable.serverEvidenceId: model.isPending
          ? null
          : model.evidenceId,
      LocalEvidenceTable.evidenceGroupId: model.evidenceGroupId,
      LocalEvidenceTable.ownerUserId: ownerUserId,
      LocalEvidenceTable.localSosId: localSosId,
      LocalEvidenceTable.sosRequestId: model.sosRequestId,
      LocalEvidenceTable.operation: operation,
      LocalEvidenceTable.evidenceTitle: model.evidenceTitle,
      LocalEvidenceTable.description: model.description,
      LocalEvidenceTable.localFilePath: primary?.localFilePath,
      LocalEvidenceTable.fileUrl: model.fileUrl.isEmpty ? null : model.fileUrl,
      LocalEvidenceTable.mediaType: model.mediaType.toLowerCase(),
      LocalEvidenceTable.fileSizeBytes: model.fileSizeBytes,
      LocalEvidenceTable.capturedAt: model.capturedAt
          ?.toUtc()
          .millisecondsSinceEpoch,
      LocalEvidenceTable.versionNumber: model.versionNumber,
      LocalEvidenceTable.versionStatus: model.versionStatus,
      LocalEvidenceTable.sourceType: model.sourceType,
      LocalEvidenceTable.syncStatus: model.syncStatus,
      LocalEvidenceTable.lastError: model.lastSyncError,
      LocalEvidenceTable.createdAt: model.createdAt
          .toUtc()
          .millisecondsSinceEpoch,
    };
  }

  EvidenceModel _fromRow(
    Map<String, Object?> row,
    List<EvidenceAttachmentModel> attachments,
  ) => EvidenceModel(
    evidenceId:
        (row[LocalEvidenceTable.serverEvidenceId] as String?) ??
        row[LocalEvidenceTable.localEvidenceId]! as String,
    evidenceGroupId: row[LocalEvidenceTable.evidenceGroupId]! as String,
    versionNumber: row[LocalEvidenceTable.versionNumber]! as int,
    versionStatus: row[LocalEvidenceTable.versionStatus]! as String,
    sosRequestId: row[LocalEvidenceTable.sosRequestId] as String?,
    sourceType: row[LocalEvidenceTable.sourceType]! as String,
    evidenceTitle: row[LocalEvidenceTable.evidenceTitle]! as String,
    description: row[LocalEvidenceTable.description] as String?,
    attachments: attachments,
    createdAt: _fromEpoch(row[LocalEvidenceTable.createdAt])!,
    localEvidenceId: row[LocalEvidenceTable.localEvidenceId]! as String,
    syncStatus: row[LocalEvidenceTable.syncStatus]! as String,
    lastSyncError: row[LocalEvidenceTable.lastError] as String?,
  );

  PendingEvidenceRecord _pendingFromRow(
    Map<String, Object?> row,
    List<EvidenceAttachmentModel> attachments,
  ) => PendingEvidenceRecord(
    model: _fromRow(row, attachments),
    operation: row[LocalEvidenceTable.operation]! as String,
  );

  DateTime? _fromEpoch(Object? value) => value is int
      ? DateTime.fromMillisecondsSinceEpoch(value, isUtc: true)
      : null;

  Future<void> _insertAttachments(
    DatabaseExecutor database,
    String localEvidenceId,
    Iterable<EvidenceAttachmentModel> attachments,
  ) async {
    await database.delete(
      LocalEvidenceAttachmentTable.name,
      where: '${LocalEvidenceAttachmentTable.localEvidenceId} = ?',
      whereArgs: [localEvidenceId],
    );
    for (final attachment in attachments) {
<<<<<<< HEAD
      await database.insert(LocalEvidenceAttachmentTable.name, {
        LocalEvidenceAttachmentTable.localAttachmentId:
            attachment.evidenceAttachmentId,
        LocalEvidenceAttachmentTable.localEvidenceId: localEvidenceId,
        LocalEvidenceAttachmentTable.mediaType: attachment.mediaType,
        LocalEvidenceAttachmentTable.localFilePath: attachment.localFilePath,
        LocalEvidenceAttachmentTable.fileUrl: attachment.fileUrl.isEmpty
            ? null
            : attachment.fileUrl,
        LocalEvidenceAttachmentTable.fileSizeBytes: attachment.fileSizeBytes,
        LocalEvidenceAttachmentTable.capturedAt: attachment.capturedAt
            ?.toUtc()
            .millisecondsSinceEpoch,
        LocalEvidenceAttachmentTable.sortOrder: attachment.sortOrder,
        LocalEvidenceAttachmentTable.createdAt: attachment.createdAt
            .toUtc()
            .millisecondsSinceEpoch,
      }, conflictAlgorithm: ConflictAlgorithm.replace);
=======
      await database.insert(
        LocalEvidenceAttachmentTable.name,
        {
          LocalEvidenceAttachmentTable.localAttachmentId:
              attachment.evidenceAttachmentId,
          LocalEvidenceAttachmentTable.localEvidenceId: localEvidenceId,
          LocalEvidenceAttachmentTable.mediaType: attachment.mediaType,
          LocalEvidenceAttachmentTable.localFilePath: attachment.localFilePath,
          LocalEvidenceAttachmentTable.fileUrl: attachment.fileUrl.isEmpty
              ? null
              : attachment.fileUrl,
          LocalEvidenceAttachmentTable.fileSizeBytes: attachment.fileSizeBytes,
          LocalEvidenceAttachmentTable.capturedAt: attachment.capturedAt
              ?.toUtc()
              .millisecondsSinceEpoch,
          LocalEvidenceAttachmentTable.sortOrder: attachment.sortOrder,
          LocalEvidenceAttachmentTable.createdAt: attachment.createdAt
              .toUtc()
              .millisecondsSinceEpoch,
        },
        conflictAlgorithm: ConflictAlgorithm.replace,
      );
>>>>>>> origin/develop
    }
  }

  Future<Map<String, List<EvidenceAttachmentModel>>> _attachmentsByEvidenceIds(
    DatabaseExecutor database,
    Iterable<String> evidenceIds,
  ) async {
    final ids = evidenceIds.toSet().toList(growable: false);
    if (ids.isEmpty) return const {};
    final placeholders = List.filled(ids.length, '?').join(',');
    final rows = await database.query(
      LocalEvidenceAttachmentTable.name,
      where:
          '${LocalEvidenceAttachmentTable.localEvidenceId} IN ($placeholders)',
      whereArgs: ids,
      orderBy: LocalEvidenceAttachmentTable.sortOrder,
    );
    final result = <String, List<EvidenceAttachmentModel>>{};
    for (final row in rows) {
      final evidenceId =
          row[LocalEvidenceAttachmentTable.localEvidenceId]! as String;
      result
          .putIfAbsent(evidenceId, () => [])
          .add(
            EvidenceAttachmentModel(
              evidenceAttachmentId:
                  row[LocalEvidenceAttachmentTable.localAttachmentId]!
                      as String,
              mediaType: row[LocalEvidenceAttachmentTable.mediaType]! as String,
              fileUrl:
                  (row[LocalEvidenceAttachmentTable.fileUrl] as String?) ?? '',
              fileSizeBytes:
                  row[LocalEvidenceAttachmentTable.fileSizeBytes]! as int,
              capturedAt: _fromEpoch(
                row[LocalEvidenceAttachmentTable.capturedAt],
              ),
              sortOrder: row[LocalEvidenceAttachmentTable.sortOrder]! as int,
              createdAt: _fromEpoch(
                row[LocalEvidenceAttachmentTable.createdAt],
              )!,
              localFilePath:
                  row[LocalEvidenceAttachmentTable.localFilePath] as String?,
            ),
          );
    }
    return result;
  }
}

class PendingEvidenceRecord {
  const PendingEvidenceRecord({required this.model, required this.operation});

  final EvidenceModel model;
  final String operation;
}
