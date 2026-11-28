class SupportAssignment {
  const SupportAssignment({
    required this.id,
    required this.sosId,
    required this.requesterName,
    required this.status,
    required this.assignedAt,
    this.requestType = 'DISPATCHER_INVITATION',
  });
  final String id, sosId, requesterName, status;
  final DateTime assignedAt;
  final String requestType;
  factory SupportAssignment.fromJson(Map<String, dynamic> json) =>
      SupportAssignment(
        id: json['assignmentId'] as String,
        requestType: json['requestType'] as String? ?? 'DISPATCHER_INVITATION',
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
