class ReportTarget {
  const ReportTarget({
    required this.type,
    required this.id,
    required this.name,
  });
  final String type;
  final String id;
  final String name;
  bool get supportsPhoto => type != 'comment';
  bool get requiresPhoto => supportsPhoto && type != 'supporter';
  String get label => switch (type) {
    'checkpoint' => 'Checkpoint',
    'dangerous_route' => 'Dangerous route',
    'danger_zone' => 'Danger zone',
    'comment' => 'Comment',
    'sos' => 'SOS request',
    'supporter' => 'Supporter',
    _ => 'Unavailable target',
  };
  bool get isValid =>
      const [
        'checkpoint',
        'dangerous_route',
        'danger_zone',
        'comment',
        'sos',
        'supporter',
      ].contains(type) &&
      RegExp(
        r'^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$',
      ).hasMatch(id) &&
      id != '00000000-0000-0000-0000-000000000000';
}

class SubmittedReport {
  const SubmittedReport(
    this.id,
    this.targetType,
    this.targetId,
    this.status,
    this.createdAt,
  );
  final String id;
  final String targetType;
  final String targetId;
  final String status;
  final DateTime createdAt;
  factory SubmittedReport.fromJson(Map<String, dynamic> json) {
    final id = json['reportId'];
    final status = json['status'];
    final targetType = json['targetType'];
    final targetId = json['targetId'];
    final createdAt = DateTime.tryParse(json['createdAt']?.toString() ?? '');
    if (id is! String ||
        id.isEmpty ||
        targetType is! String ||
        targetId is! String ||
        !ReportTarget(type: targetType, id: targetId, name: '').isValid ||
        status is! String ||
        !const ['pending', 'reviewing', 'valid', 'invalid'].contains(status) ||
        createdAt == null) {
      throw const FormatException('Invalid report confirmation.');
    }
    return SubmittedReport(id, targetType, targetId, status, createdAt);
  }
}

class ReportSubmissionAccess {
  const ReportSubmissionAccess({
    required this.isAllowed,
    required this.remaining,
    required this.limit,
    required this.message,
    required this.seriousSafetyReportsAlwaysAccepted,
  });
  final bool isAllowed;
  final int remaining;
  final int limit;
  final String message;
  final bool seriousSafetyReportsAlwaysAccepted;
  factory ReportSubmissionAccess.fromJson(Map<String, dynamic> json) {
    if (json['isAllowed'] is! bool ||
        json['remaining'] is! int ||
        json['limit'] is! int ||
        json['message'] is! String ||
        json['seriousSafetyReportsAlwaysAccepted'] is! bool) {
      throw const FormatException('Invalid report submission access.');
    }
    return ReportSubmissionAccess(
      isAllowed: json['isAllowed'] as bool,
      remaining: json['remaining'] as int,
      limit: json['limit'] as int,
      message: json['message'] as String,
      seriousSafetyReportsAlwaysAccepted:
          json['seriousSafetyReportsAlwaysAccepted'] as bool,
    );
  }
}
