import 'package:community_emergency_sos/data/local/dao/evidence_dao.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/local/tables/local_tables.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/evidence_draft.dart';
import 'package:community_emergency_sos/models/evidence_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const userId = '018f47a0-7b7c-7000-8000-000000000001';
  const localId = '018f47a0-7b7c-7000-8000-000000000002';
  EvidenceAttachmentModel attachment({
    String id = '018f47a0-7b7c-7000-8000-000000000005',
    String fileUrl = '',
    String? localFilePath = 'queued.jpg',
  }) => EvidenceAttachmentModel(
    evidenceAttachmentId: id,
    mediaType: 'image',
    fileUrl: fileUrl,
    fileSizeBytes: 42,
    sortOrder: 1,
    createdAt: DateTime.utc(2026),
    localFilePath: localFilePath,
  );

  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  setUp(() async {
    await LocalDatabase.shared.close();
    final database = await LocalDatabase.shared.instance;
    await database.delete(SyncQueueTable.name);
    await database.delete(LocalEvidenceTable.name);
    await database.delete(AppUserCacheTable.name);
    await database.insert(AppUserCacheTable.name, {
      AppUserCacheTable.userId: userId,
      AppUserCacheTable.fullName: 'Evidence User',
      AppUserCacheTable.email: 'evidence@example.test',
      AppUserCacheTable.userType: 'Customer',
      AppUserCacheTable.sosSettingsUpdatedAt: 1,
      AppUserCacheTable.updatedAt: 1,
    });
  });

  tearDown(() => LocalDatabase.shared.close());

  test('enqueue stores Evidence and sync operation atomically', () async {
    final dao = EvidenceDao(LocalDatabase.shared);

    final pending = await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Queued evidence'),
      attachments: [attachment()],
    );

    expect(pending.isPending, isTrue);
    expect(pending.localFilePath, 'queued.jpg');
    final database = await LocalDatabase.shared.instance;
    final queue = await database.query(SyncQueueTable.name);
    expect(queue, hasLength(1));
    expect(queue.single[SyncQueueTable.entityType], 'EVIDENCE');
    expect(queue.single[SyncQueueTable.status], 'PENDING');
    final visible = await dao.getVisible(userId);
    expect(visible, hasLength(1));
    expect(visible.single.localFilePath, 'queued.jpg');
  });

  test('markSuccess replaces pending row with server Evidence', () async {
    final dao = EvidenceDao(LocalDatabase.shared);
    final pending = await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Queued evidence'),
      attachments: [attachment()],
    );
    final server = EvidenceModel(
      evidenceId: '018f47a0-7b7c-7000-8000-000000000003',
      evidenceGroupId: pending.evidenceGroupId,
      versionNumber: 1,
      versionStatus: 'ACTIVE',
      sourceType: 'MANUAL',
      evidenceTitle: pending.evidenceTitle,
      attachments: [
        attachment(
          id: '018f47a0-7b7c-7000-8000-000000000006',
          fileUrl: 'https://example.test/evidence.jpg',
          localFilePath: null,
        ),
      ],
      createdAt: DateTime.utc(2026),
    );

    await dao.markSuccess(userId, localId, server);

    final visible = await dao.getVisible(userId);
    expect(visible, hasLength(1));
    expect(visible.single.evidenceId, server.evidenceId);
    expect(visible.single.syncStatus, 'SYNCED');
  });

  test(
    'cache keeps succeeded local data until its group is confirmed',
    () async {
      final dao = EvidenceDao(LocalDatabase.shared);
      await dao.enqueue(
        localEvidenceId: localId,
        ownerUserId: userId,
        draft: const EvidenceDraft(title: 'Already uploaded'),
        attachments: [attachment()],
      );
      final database = await LocalDatabase.shared.instance;
      await database.update(
        SyncQueueTable.name,
        {SyncQueueTable.status: 'SUCCEEDED'},
        where: '${SyncQueueTable.entityId} = ?',
        whereArgs: [localId],
      );
      await database.update(
        LocalEvidenceTable.name,
        {LocalEvidenceTable.syncStatus: 'UPLOADING'},
        where: '${LocalEvidenceTable.localEvidenceId} = ?',
        whereArgs: [localId],
      );

      final server = EvidenceModel(
        evidenceId: '018f47a0-7b7c-7000-8000-000000000004',
        evidenceGroupId: '018f47a0-7b7c-7000-8000-000000000004',
        versionNumber: 1,
        versionStatus: 'ACTIVE',
        sourceType: 'MANUAL',
        evidenceTitle: 'Already uploaded',
        attachments: [
          attachment(
            id: '018f47a0-7b7c-7000-8000-000000000007',
            fileUrl: 'https://example.test/uploaded.jpg',
            localFilePath: null,
          ),
        ],
        createdAt: DateTime.utc(2026),
      );

      await dao.cacheServerItems(userId, [server]);

      final visible = await dao.getVisible(userId);
      expect(visible, hasLength(2));
      expect(visible.any((item) => item.evidenceId == localId), isTrue);
      expect(
        visible.any((item) => item.evidenceId == server.evidenceId),
        isTrue,
      );
    },
  );

  test('empty server list does not erase recently synced evidence', () async {
    final dao = EvidenceDao(LocalDatabase.shared);
    final pending = await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Recently synced'),
      attachments: [attachment()],
    );
    final server = EvidenceModel(
      evidenceId: '018f47a0-7b7c-7000-8000-000000000003',
      evidenceGroupId: pending.evidenceGroupId,
      versionNumber: 1,
      versionStatus: 'ACTIVE',
      sourceType: 'MANUAL',
      evidenceTitle: pending.evidenceTitle,
      attachments: [
        attachment(
          id: '018f47a0-7b7c-7000-8000-000000000006',
          fileUrl: 'https://example.test/evidence.jpg',
          localFilePath: null,
        ),
      ],
      createdAt: DateTime.utc(2026),
    );
    await dao.markSuccess(userId, localId, server);

    await dao.cacheServerItems(userId, const []);

    final visible = await dao.getVisible(userId);
    expect(visible, hasLength(1));
    expect(visible.single.evidenceId, server.evidenceId);
  });

  test('permanent sync failure is not selected for retry', () async {
    final dao = EvidenceDao(LocalDatabase.shared);
    await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Invalid evidence'),
      attachments: [attachment()],
    );

    await dao.markPermanentFailure(localId, 'The file is invalid.');

    final ready = await dao.getReadyPending(userId, force: true);
    final visible = await dao.getVisible(userId);
    final database = await LocalDatabase.shared.instance;
    final queue = (await database.query(
      SyncQueueTable.name,
      where: '${SyncQueueTable.entityId} = ?',
      whereArgs: [localId],
    )).single;
    expect(ready, isEmpty);
    expect(visible.single.syncStatus, 'FAILED');
    expect(queue[SyncQueueTable.status], 'FAILED');
    expect(queue[SyncQueueTable.lastErrorCode], 'PERMANENT_ERROR');
  });

  test('rate limit retry honors the server Retry-After delay', () async {
    final dao = EvidenceDao(LocalDatabase.shared);
    await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Rate limited evidence'),
      attachments: [attachment()],
    );
    final beforeRetry = DateTime.now().toUtc();

    await dao.markRetry(
      localId,
      const AppFailure(
        FailureKind.network,
        'Try again later.',
        statusCode: 429,
        retryAfterSeconds: 37,
      ),
    );

    final afterRetry = DateTime.now().toUtc();
    final database = await LocalDatabase.shared.instance;
    final queue = (await database.query(
      SyncQueueTable.name,
      where: '${SyncQueueTable.entityId} = ?',
      whereArgs: [localId],
    )).single;
    final nextAttemptAt = DateTime.fromMillisecondsSinceEpoch(
      queue[SyncQueueTable.nextAttemptAt]! as int,
      isUtc: true,
    );
    expect(
      nextAttemptAt.millisecondsSinceEpoch,
      greaterThanOrEqualTo(
        beforeRetry.add(const Duration(seconds: 37)).millisecondsSinceEpoch,
      ),
    );
    expect(
      nextAttemptAt.millisecondsSinceEpoch,
      lessThanOrEqualTo(
        afterRetry.add(const Duration(seconds: 37)).millisecondsSinceEpoch,
      ),
    );
    expect(queue[SyncQueueTable.status], 'RETRY_WAIT');
  });

  test('discardLocalEvidence removes its row and sync operation', () async {
    final dao = EvidenceDao(LocalDatabase.shared);
    await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Discard me'),
      attachments: [attachment()],
    );

    final paths = await dao.discardLocalEvidence(userId, localId);

    final database = await LocalDatabase.shared.instance;
    expect(paths, ['queued.jpg']);
    expect(await dao.getVisible(userId), isEmpty);
    expect(
      await database.query(
        SyncQueueTable.name,
        where: '${SyncQueueTable.entityId} = ?',
        whereArgs: [localId],
      ),
      isEmpty,
    );
  });
}
