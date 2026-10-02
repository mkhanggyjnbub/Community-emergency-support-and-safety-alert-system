import 'evidence_model.dart';

class EvidenceDraft {
  const EvidenceDraft({
    required this.title,
    this.description,
    this.localFilePaths = const [],
    this.retainedAttachments = const [],
    this.localSosId,
    this.sosRequestId,
    this.sourceType = 'MANUAL',
    this.initial,
  });

  final String title;
  final String? description;
  final List<String> localFilePaths;
  final List<EvidenceAttachmentModel> retainedAttachments;
  final String? localSosId;
  final String? sosRequestId;
  final String sourceType;
  final EvidenceModel? initial;
}
