import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/app_failure.dart';
import '../../models/evidence_draft.dart';
import '../../models/evidence_model.dart';
import '../../utils/uuid_v7.dart';
import '../local/dao/evidence_dao.dart';
import '../local/evidence_file_outbox.dart';
import '../local/evidence_access_cache.dart';
import '../remote/api_client.dart';
import '../remote/evidence_api.dart';
import 'evidence_repository.dart';

class LocalFirstEvidenceRepository implements EvidenceRepository {
  static const _maximumFileSizeBytes = 20 * 1024 * 1024;

  const LocalFirstEvidenceRepository(
    this._dao,
    this._api,
    this._outbox,
    this._accessCache,
  );

  final EvidenceDao _dao;
  final EvidenceApi _api;
  final EvidenceFileOutbox _outbox;
  final EvidenceAccessCache _accessCache;

  @override
  Future<EvidenceAccessStatus> getAccess(String userId) async {
    try {
      final status = await _guard(() => _api.getAccess(userId));
      await _accessCache.save(userId, status);
      return status;
    } on AppFailure catch (error) {
      final cached = await _accessCache.read(userId);
      if (error.kind == FailureKind.network && cached != null) return cached;
      rethrow;
    }
  }

  @override
  Future<EvidenceAccessStatus> createPin(
    String userId,
    String pin,
    String confirmation,
  ) async {
    final status = await _guard(() => _api.setPin(userId, pin, confirmation));
    await _accessCache.save(userId, status);
    return status;
  }

  @override
  Future<void> changePin(
    String userId,
    String currentPin,
    String newPin,
    String confirmation,
  ) => _guard(() => _api.changePin(userId, currentPin, newPin, confirmation));

  @override
  Future<void> setAccess(String userId, bool enabled, {String? pin}) async {
    await _guard(() => _api.setAccess(userId, enabled, pin: pin));
    await _accessCache.save(
      userId,
      EvidenceAccessStatus(isEnabled: enabled, hasPin: true),
    );
  }

  @override
  Future<void> verifyPin(String userId, String pin) =>
      _guard(() => _api.verifyPin(userId, pin));

  @override
  Future<List<EvidenceModel>> getAll(String userId) async {
    try {
      final serverItems = await _guard(() => _api.getAll(userId));
      final completedFiles = await _dao.cacheServerItems(userId, serverItems);
      for (final filePath in completedFiles) {
        await _outbox.remove(filePath);
      }
    } on AppFailure catch (error) {
      final cached = await _dao.getVisible(userId);
      if (error.kind == FailureKind.network && cached.isNotEmpty) return cached;
      rethrow;
    }
    return _dao.getVisible(userId);
  }

  @override
  Future<List<EvidenceModel>> getCached(String userId) =>
      _dao.getVisible(userId);

  @override
  Future<EvidenceDetailModel> getDetail(
    String userId,
    String groupId,
    String pin,
  ) => _guard(() => _api.getDetail(userId, groupId, pin));

  @override
  Future<EvidenceModel> save(String userId, EvidenceDraft draft) async {
    final localId = UuidV7.generate();
    final outboxFiles = <OutboxFile>[];
    try {
      for (var index = 0; index < draft.localFilePaths.length; index++) {
        outboxFiles.add(
          await _outbox.persist(
            draft.localFilePaths[index],
            '${localId}_$index',
          ),
        );
      }
      final retained = draft.retainedAttachments.isNotEmpty
          ? draft.retainedAttachments
          : draft.localFilePaths.isEmpty
          ? draft.initial?.attachments ?? const <EvidenceAttachmentModel>[]
          : const <EvidenceAttachmentModel>[];
      final now = DateTime.now().toUtc();
      final attachments = <EvidenceAttachmentModel>[
        ...retained,
        ...outboxFiles.map(
          (file) => EvidenceAttachmentModel(
            evidenceAttachmentId: UuidV7.generate(),
            mediaType: file.mediaType,
            fileUrl: '',
            fileSizeBytes: file.sizeBytes,
            capturedAt: now,
            sortOrder: 1,
            createdAt: now,
            localFilePath: file.path,
          ),
        ),
      ];
      if (attachments.isEmpty || attachments.length > 5) {
        throw const AppFailure(
          FailureKind.validation,
          'Evidence must contain between one and five files.',
        );
      }
      if (attachments.where((item) => item.isAudio).length > 1) {
        throw const AppFailure(
          FailureKind.validation,
          'Evidence can contain only one audio recording.',
        );
      }
      if (attachments.any(
        (item) =>
            item.fileSizeBytes <= 0 ||
            item.fileSizeBytes > _maximumFileSizeBytes,
      )) {
        throw const AppFailure(
          FailureKind.validation,
          'Each Evidence file must be between 1 byte and 20 MB.',
        );
      }
      final ordered = [
        for (var index = 0; index < attachments.length; index++)
          EvidenceAttachmentModel(
            evidenceAttachmentId: attachments[index].evidenceAttachmentId,
            mediaType: attachments[index].mediaType,
            fileUrl: attachments[index].fileUrl,
            fileSizeBytes: attachments[index].fileSizeBytes,
            capturedAt: attachments[index].capturedAt,
            sortOrder: index + 1,
            createdAt: attachments[index].createdAt,
            localFilePath: attachments[index].localFilePath,
          ),
      ];
      return await _dao.enqueue(
        localEvidenceId: localId,
        ownerUserId: userId,
        draft: draft,
        attachments: ordered,
      );
    } catch (_) {
      for (final file in outboxFiles) {
        await _outbox.remove(file.path);
      }
      rethrow;
    }
  }

  @override
  Future<int> synchronizePending(
    String userId,
    String pin, {
    bool force = false,
    FutureOr<void> Function()? onProgress,
  }) async {
    final pending = await _dao.getReadyPending(userId, force: force);
    var successCount = 0;
    for (final record in pending) {
      final localId = record.model.localEvidenceId!;
      if (!await _dao.claim(localId)) continue;
      await _notifyProgress(onProgress);
      final uploadedFiles = <EvidenceUploadModel>[];
      try {
        final syncedAttachments = <Map<String, Object?>>[];
        for (final attachment in record.model.attachments) {
          EvidenceUploadModel? upload;
          if (attachment.localFilePath != null) {
            upload = await _guard(
              () => _api.uploadFile(userId, pin, attachment.localFilePath!),
            );
            uploadedFiles.add(upload!);
          }
          syncedAttachments.add({
            'mediaType': upload?.mediaType ?? attachment.mediaType,
            'fileUrl': upload?.fileUrl ?? attachment.fileUrl,
            'fileSizeBytes': upload?.fileSizeBytes ?? attachment.fileSizeBytes,
            'capturedAt': attachment.capturedAt?.toUtc().toIso8601String(),
            'sortOrder': attachment.sortOrder,
          });
        }
        final model = record.model;
        final request = <String, Object?>{
          'clientRequestId': localId,
          'userId': userId,
          'pin': pin,
          'sosRequestId': model.sosRequestId,
          'evidenceTitle': model.evidenceTitle,
          'description': model.description,
          'attachments': syncedAttachments,
        };
        final saved = await _guard(
          () => record.operation == 'CREATE'
              ? _api.create(request)
              : _api.update(model.evidenceGroupId, request),
        );
        final referencedUrls = saved.attachments
            .map((attachment) => attachment.fileUrl)
            .toSet();
        for (final upload in uploadedFiles.where(
          (upload) => !referencedUrls.contains(upload.fileUrl),
        )) {
          await _deleteUnreferencedUpload(userId, pin, upload.fileUrl);
        }
        await _dao.markSuccess(userId, localId, saved);
        for (final attachment in model.attachments) {
          await _outbox.remove(attachment.localFilePath);
        }
        successCount++;
        await _notifyProgress(onProgress);
      } catch (error) {
        for (final upload in uploadedFiles) {
          try {
            await _api.deleteUploadedFile(userId, pin, upload.fileUrl);
          } catch (_) {
            // Keep the sync failure as the primary error.
          }
        }
        if (_isRetryable(error)) {
          await _dao.markRetry(localId, error);
        } else {
          await _dao.markPermanentFailure(localId, error);
        }
        await _notifyProgress(onProgress);
      }
    }
    return successCount;
  }

  Future<void> _notifyProgress(FutureOr<void> Function()? onProgress) async {
    if (onProgress == null) return;
    try {
      await onProgress();
    } catch (_) {
      // A UI refresh must never change the outcome of a queued sync operation.
    }
  }

  Future<void> _deleteUnreferencedUpload(
    String userId,
    String pin,
    String fileUrl,
  ) async {
    try {
      await _api.deleteUploadedFile(userId, pin, fileUrl);
    } catch (_) {
      // Cleanup is best-effort after the Evidence record is already durable.
    }
  }

  bool _isRetryable(Object error) {
    if (error is! AppFailure) return false;
    if (error.kind == FailureKind.network) return true;
    return error.kind == FailureKind.server &&
        error.statusCode != null &&
        error.statusCode! >= 500;
  }

  @override
  Future<void> delete(String userId, String groupId, String pin) async {
    await _guard(() => _api.delete(userId, groupId, pin));
    await _dao.removeGroup(userId, groupId);
  }

  @override
  Future<void> discardLocal(String userId, String localEvidenceId) async {
    final paths = await _dao.discardLocalEvidence(userId, localEvidenceId);
    for (final path in paths) {
      await _outbox.remove(path);
    }
  }

  @override
  Future<List<int>> downloadFile(String fileUrl, String pin) =>
      _guard(() => _api.downloadFile(fileUrl, pin));

  Future<T> _guard<T>(Future<T> Function() operation) async {
    try {
      return await operation();
    } on ApiException catch (error) {
      throw _mapApiFailure(error);
    } on FormatException catch (error) {
      throw AppFailure(FailureKind.server, error.message);
    } on AppFailure {
      rethrow;
    } on TimeoutException catch (_) {
      throw const AppFailure(
        FailureKind.network,
        'The server did not respond in time. Check your network connection.',
      );
    } on SocketException catch (_) {
      throw const AppFailure(
        FailureKind.network,
        'Cannot connect to the server. Check your network connection.',
      );
    } on http.ClientException catch (_) {
      throw const AppFailure(
        FailureKind.network,
        'Cannot connect to the server. Check your network connection.',
      );
    }
  }

  AppFailure _mapApiFailure(ApiException error) {
    var message = 'Request failed.';
    try {
      final body = jsonDecode(error.message);
      if (body is Map && body['message'] is String) {
        message = body['message'] as String;
      }
    } catch (_) {
      if (error.message.trim().isNotEmpty) message = error.message;
    }
    final kind = switch (error.statusCode) {
      400 => FailureKind.validation,
      401 || 403 => FailureKind.unauthorized,
      404 => FailureKind.notFound,
      409 => FailureKind.conflict,
      _ => FailureKind.server,
    };
    return AppFailure(kind, message, statusCode: error.statusCode);
  }
}
