class EvidenceAccessRequestModel {
  const EvidenceAccessRequestModel({
    required this.id,
    required this.adminName,
    required this.reason,
    required this.permissions,
    required this.evidenceIds,
    required this.status,
    required this.createdAt,
    required this.expiresAt,
    this.sosId,
    this.grant,
  });
  final String id, adminName, reason, status;
  final String? sosId;
  final List<String> permissions, evidenceIds;
  final DateTime createdAt, expiresAt;
  final EvidenceAccessGrantModel? grant;
  factory EvidenceAccessRequestModel.fromJson(Map<String, dynamic> json) =>
      EvidenceAccessRequestModel(
        id: json['requestId'].toString(),
        adminName: (json['adminName'] ?? 'Administrator').toString(),
        reason: (json['reason'] ?? '').toString(),
        status: (json['status'] ?? '').toString(),
        sosId: json['targetSosRequestId']?.toString(),
        permissions: (json['permissions'] as List? ?? const [])
            .map((e) => e.toString())
            .toList(),
        evidenceIds: (json['evidenceIds'] as List? ?? const [])
            .map((e) => e.toString())
            .toList(),
        createdAt: DateTime.parse(json['createdAt'].toString()),
        expiresAt: DateTime.parse(json['requestExpiresAt'].toString()),
        grant: json['grant'] is Map
            ? EvidenceAccessGrantModel.fromJson(
                Map<String, dynamic>.from(json['grant'] as Map),
              )
            : null,
      );
}

class EvidenceAccessGrantModel {
  const EvidenceAccessGrantModel({
    required this.id,
    required this.requestId,
    required this.adminName,
    required this.permissions,
    required this.evidenceIds,
    required this.grantedAt,
    required this.expiresAt,
    required this.status,
  });
  final String id, requestId, adminName, status;
  final List<String> permissions, evidenceIds;
  final DateTime grantedAt, expiresAt;
  factory EvidenceAccessGrantModel.fromJson(Map<String, dynamic> json) =>
      EvidenceAccessGrantModel(
        id: json['grantId'].toString(),
        requestId: json['requestId'].toString(),
        adminName: (json['adminName'] ?? 'Administrator').toString(),
        status: (json['status'] ?? '').toString(),
        permissions: (json['permissions'] as List? ?? const [])
            .map((e) => e.toString())
            .toList(),
        evidenceIds: (json['evidenceIds'] as List? ?? const [])
            .map((e) => e.toString())
            .toList(),
        grantedAt: DateTime.parse(json['grantedAt'].toString()),
        expiresAt: DateTime.parse(json['expiresAt'].toString()),
      );
}
