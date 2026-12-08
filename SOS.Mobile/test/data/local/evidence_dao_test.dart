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

  // Mục đích: lưu bản nháp Evidence và hàng đợi đồng bộ trong cùng giao dịch SQLite.
  test('[UT138-01] CreateEvidence_EnqueueDraft_StoresEvidenceAndSyncJob', () async {
    // Arrange: Chuẩn bị DAO và một bản nháp có tệp đính kèm.
    final dao = EvidenceDao(LocalDatabase.shared);

    // Act: Đưa bản nháp vào hàng đợi đồng bộ.
    final pending = await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Queued evidence'),
      attachments: [attachment()],
    );

    // Assert: Bản nháp hiển thị và hàng đợi có đúng một tác vụ PENDING.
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

  // Mục đích: thay bản nháp bằng Evidence từ server sau khi đồng bộ thành công.
  test('[UT138-02] CreateEvidence_SyncSuccess_ReplacesPendingWithServerRow', () async {
    // Arrange: Lưu bản nháp và chuẩn bị bản ghi server cùng nhóm.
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

    // Act: Đánh dấu đồng bộ thành công.
    await dao.markSuccess(userId, localId, server);

    // Assert: Chỉ bản ghi server còn hiển thị và trạng thái là SYNCED.
    final visible = await dao.getVisible(userId);
    expect(visible, hasLength(1));
    expect(visible.single.evidenceId, server.evidenceId);
    expect(visible.single.syncStatus, 'SYNCED');
  });

  // Mục đích: giữ dữ liệu local vừa tải lên cho tới khi server xác nhận đúng nhóm.
  test(
    '[UT138-03] ViewEvidences_UnconfirmedServerGroup_KeepsLocalDraft',
    () async {
      // Arrange: Bản nháp local ở trạng thái upload và server trả nhóm khác.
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

      // Act: Ghi danh sách bằng chứng server vào cache.
      await dao.cacheServerItems(userId, [server]);

      // Assert: Cả bản nháp local và bản ghi server vẫn hiển thị.
      final visible = await dao.getVisible(userId);
      expect(visible, hasLength(2));
      expect(visible.any((item) => item.evidenceId == localId), isTrue);
      expect(
        visible.any((item) => item.evidenceId == server.evidenceId),
        isTrue,
      );
    },
  );

  // Mục đích: danh sách server rỗng tạm thời không xóa Evidence mới đồng bộ.
  test('[UT138-04] ViewEvidences_EmptyServerRefresh_PreservesRecentSync', () async {
    // Arrange: Đồng bộ bản nháp thành công và lưu bản ghi server.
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

    // Act: Làm mới cache bằng danh sách server rỗng.
    await dao.cacheServerItems(userId, const []);

    // Assert: Evidence mới đồng bộ vẫn hiển thị.
    final visible = await dao.getVisible(userId);
    expect(visible, hasLength(1));
    expect(visible.single.evidenceId, server.evidenceId);
  });

  // Mục đích: lỗi đồng bộ vĩnh viễn không được chọn để thử lại.
  test('[UT138-05] CreateEvidence_PermanentSyncFailure_ExcludesRetry', () async {
    // Arrange: Tạo bản nháp đang chờ đồng bộ.
    final dao = EvidenceDao(LocalDatabase.shared);
    await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Invalid evidence'),
      attachments: [attachment()],
    );

    // Act: Ghi lỗi file không hợp lệ là lỗi vĩnh viễn.
    await dao.markPermanentFailure(localId, 'The file is invalid.');

    // Assert: Không có tác vụ sẵn sàng thử lại và trạng thái lưu là FAILED.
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

  // Mục đích: lần thử lại sau giới hạn tốc độ tuân theo Retry-After của server.
  test('[UT138-06] CreateEvidence_RateLimitedSync_SchedulesServerRetryDelay', () async {
    // Arrange: Tạo bản nháp và ghi thời điểm trước khi nhận lỗi 429.
    final dao = EvidenceDao(LocalDatabase.shared);
    await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Rate limited evidence'),
      attachments: [attachment()],
    );
    final beforeRetry = DateTime.now().toUtc();

    // Act: Ghi lỗi 429 với Retry-After bằng 37 giây.
    await dao.markRetry(
      localId,
      const AppFailure(
        FailureKind.network,
        'Try again later.',
        statusCode: 429,
        retryAfterSeconds: 37,
      ),
    );

    // Assert: Lần thử tiếp theo nằm trong khoảng 37 giây và trạng thái RETRY_WAIT.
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

  // Mục đích: bỏ bản nháp local thì xóa cả bản ghi và tác vụ đồng bộ liên quan.
  test('[UT138-07] DeleteEvidence_DiscardLocalDraft_RemovesRowAndSyncJob', () async {
    // Arrange: Tạo bản nháp có tệp local đang chờ đồng bộ.
    final dao = EvidenceDao(LocalDatabase.shared);
    await dao.enqueue(
      localEvidenceId: localId,
      ownerUserId: userId,
      draft: const EvidenceDraft(title: 'Discard me'),
      attachments: [attachment()],
    );

    // Act: Bỏ bản nháp local.
    final paths = await dao.discardLocalEvidence(userId, localId);

    // Assert: Trả đường dẫn file và không còn bản ghi hay tác vụ trong SQLite.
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
