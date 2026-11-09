class SupportAssignment {
  const SupportAssignment({
    required this.id,
    required this.sosId,
    required this.requesterName,
    required this.status,
    required this.assignedAt,
  });
  final String id, sosId, requesterName, status;
  final DateTime assignedAt;
  factory SupportAssignment.fromJson(Map<String, dynamic> json) =>
      SupportAssignment(
        id: json['assignmentId'] as String,
        sosId: json['sosRequestId'] as String,
        requesterName: json['requesterName'] as String,
        status: json['status'] as String,
        assignedAt: DateTime.parse(
          '${json['assignedAt']}'.endsWith('Z')
              ? '${json['assignedAt']}'
              : '${json['assignedAt']}Z',
        ).toLocal(),
      );
}
