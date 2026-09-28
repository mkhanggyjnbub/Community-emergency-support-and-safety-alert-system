class EvidenceAccessStatus {
  const EvidenceAccessStatus({
    required this.isEnabled,
    required this.hasPin,
    this.lockedUntil,
  });
  final bool isEnabled;
  final bool hasPin;
  final DateTime? lockedUntil;

  factory EvidenceAccessStatus.fromJson(Map<String, Object?> json) =>
      EvidenceAccessStatus(
        isEnabled: json['isEnabled'] == true,
        hasPin: json['hasPin'] == true,
        lockedUntil: DateTime.tryParse(json['lockedUntil']?.toString() ?? ''),
      );
}

class EvidenceAttachmentModel {
  const EvidenceAttachmentModel({
    required this.evidenceAttachmentId,
    required this.mediaType,
    required this.fileUrl,
    required this.fileSizeBytes,
    required this.sortOrder,
    required this.createdAt,
    this.capturedAt,
    this.localFilePath,
  });

  final String evidenceAttachmentId;
  final String mediaType;
  final String fileUrl;
  final int fileSizeBytes;
  final DateTime? capturedAt;
  final int sortOrder;
  final DateTime createdAt;
  final String? localFilePath;

  bool get isImage => mediaType.toLowerCase() == 'image';
  bool get isAudio => mediaType.toLowerCase() == 'audio';

  factory EvidenceAttachmentModel.fromJson(Map<String, Object?> json) =>
      EvidenceAttachmentModel(
        evidenceAttachmentId: json['evidenceAttachmentId']! as String,
        mediaType: json['mediaType']! as String,
        fileUrl: json['fileUrl']! as String,
        fileSizeBytes: (json['fileSizeBytes']! as num).toInt(),
        capturedAt: DateTime.tryParse(json['capturedAt']?.toString() ?? ''),
        sortOrder: (json['sortOrder']! as num).toInt(),
        createdAt: DateTime.parse(json['createdAt']! as String),
      );
}

class EvidenceModel {
  const EvidenceModel({
    required this.evidenceId,
    required this.evidenceGroupId,
    required this.versionNumber,
    required this.versionStatus,
    required this.sourceType,
    required this.evidenceTitle,
    required this.attachments,
    required this.createdAt,
    this.sosRequestId,
    this.description,
    this.localEvidenceId,
    this.syncStatus = 'SYNCED',
    this.lastSyncError,
  });

  final String evidenceId;
  final String evidenceGroupId;
  final int versionNumber;
  final String versionStatus;
  final String? sosRequestId;
  final String sourceType;
  final String evidenceTitle;
  final String? description;
  final List<EvidenceAttachmentModel> attachments;
  final DateTime createdAt;
  final String? localEvidenceId;
  final String syncStatus;
  final String? lastSyncError;

  bool get isPending => syncStatus != 'SYNCED';
  bool get isRetryable => syncStatus == 'PENDING' || syncStatus == 'UPLOADING';
  bool get hasSyncFailed => syncStatus == 'FAILED';
  List<EvidenceAttachmentModel> get imageAttachments =>
      attachments.where((item) => item.isImage).toList(growable: false);
  EvidenceAttachmentModel? get audioAttachment {
    for (final attachment in attachments) {
      if (attachment.isAudio) return attachment;
    }
    return null;
  }

  EvidenceAttachmentModel? get primaryAttachment => imageAttachments.isNotEmpty
      ? imageAttachments.first
      : attachments.firstOrNull;
  String get mediaType => primaryAttachment?.mediaType ?? 'image';
  String get fileUrl => primaryAttachment?.fileUrl ?? '';
  int get fileSizeBytes =>
      attachments.fold(0, (sum, item) => sum + item.fileSizeBytes);
  DateTime? get capturedAt => primaryAttachment?.capturedAt;
  String? get localFilePath => primaryAttachment?.localFilePath;
  bool get hasImage => imageAttachments.any(
    (item) => item.localFilePath != null || item.fileUrl.startsWith('http'),
  );
  String get mediaSummary {
    final imageCount = imageAttachments.length;
    final hasAudio = audioAttachment != null;
    if (imageCount > 0 && hasAudio) return '$imageCount IMAGE + AUDIO';
    if (imageCount > 0) return imageCount == 1 ? 'IMAGE' : '$imageCount IMAGES';
    return hasAudio ? 'AUDIO' : 'FILE';
  }

  factory EvidenceModel.fromJson(Map<String, Object?> json) => EvidenceModel(
    evidenceId: json['evidenceId']! as String,
    evidenceGroupId: json['evidenceGroupId']! as String,
    versionNumber: (json['versionNumber']! as num).toInt(),
    versionStatus: json['versionStatus']! as String,
    sosRequestId: json['sosRequestId'] as String?,
    sourceType: json['sourceType']! as String,
    evidenceTitle: json['evidenceTitle']! as String,
    description: json['description'] as String?,
    attachments: (json['attachments']! as List)
        .map(
          (item) => EvidenceAttachmentModel.fromJson(
            Map<String, Object?>.from(item as Map),
          ),
        )
        .toList(growable: false),
    createdAt: DateTime.parse(json['createdAt']! as String),
  );

  EvidenceModel copyWith({String? syncStatus, String? lastSyncError}) =>
      EvidenceModel(
        evidenceId: evidenceId,
        evidenceGroupId: evidenceGroupId,
        versionNumber: versionNumber,
        versionStatus: versionStatus,
        sosRequestId: sosRequestId,
        sourceType: sourceType,
        evidenceTitle: evidenceTitle,
        description: description,
        attachments: attachments,
        createdAt: createdAt,
        localEvidenceId: localEvidenceId,
        syncStatus: syncStatus ?? this.syncStatus,
        lastSyncError: lastSyncError ?? this.lastSyncError,
      );
}

class EvidenceDetailModel {
  const EvidenceDetailModel({
    required this.activeVersion,
    required this.versionHistory,
  });
  final EvidenceModel activeVersion;
  final List<EvidenceModel> versionHistory;

  factory EvidenceDetailModel.fromJson(Map<String, Object?> json) =>
      EvidenceDetailModel(
        activeVersion: EvidenceModel.fromJson(
          Map<String, Object?>.from(json['activeVersion']! as Map),
        ),
        versionHistory: (json['versionHistory']! as List)
            .map(
              (item) => EvidenceModel.fromJson(
                Map<String, Object?>.from(item as Map),
              ),
            )
            .toList(),
      );
}

class EvidenceUploadModel {
  const EvidenceUploadModel({
    required this.fileUrl,
    required this.fileSizeBytes,
    required this.mediaType,
  });
  final String fileUrl;
  final int fileSizeBytes;
  final String mediaType;

  factory EvidenceUploadModel.fromJson(Map<String, Object?> json) =>
      EvidenceUploadModel(
        fileUrl: json['fileUrl']! as String,
        fileSizeBytes: (json['fileSizeBytes']! as num).toInt(),
        mediaType: json['mediaType']! as String,
      );
}
