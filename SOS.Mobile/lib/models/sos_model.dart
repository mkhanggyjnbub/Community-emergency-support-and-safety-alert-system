import 'dart:convert';

enum SosStatus { open, cancelled, completed }

class ActiveSosMapItem {
  const ActiveSosMapItem({
    required this.id,
    required this.requesterUserId,
    required this.requesterName,
    required this.latitude,
    required this.longitude,
    required this.locationCapturedAt,
    required this.dangerLevel,
    required this.status,
    required this.triggeredAt,
    this.locationAccuracyM,
    this.acceptedSupporterCount = 0,
  });

  final String id;
  final String requesterUserId;
  final String requesterName;
  final double latitude;
  final double longitude;
  final double? locationAccuracyM;
  final DateTime locationCapturedAt;
  final String dangerLevel;
  final String status;
  final DateTime triggeredAt;
  final int acceptedSupporterCount;

  factory ActiveSosMapItem.fromApiJson(Map<String, Object?> json) {
    DateTime readDate(String key) {
      final value = json[key];
      if (value is! String) {
        throw FormatException('SOS map field $key must be a timestamp.');
      }
      return DateTime.parse(value).toUtc();
    }

    return ActiveSosMapItem(
      id: json['sosRequestId']! as String,
      requesterUserId: json['requesterUserId']! as String,
      requesterName: json['requesterName']! as String,
      latitude: (json['latitude']! as num).toDouble(),
      longitude: (json['longitude']! as num).toDouble(),
      locationAccuracyM: (json['locationAccuracyM'] as num?)?.toDouble(),
      locationCapturedAt: readDate('locationCapturedAt'),
      dangerLevel: json['dangerLevel']! as String,
      status: json['status']! as String,
      triggeredAt: readDate('triggeredAt'),
      acceptedSupporterCount:
          (json['acceptedSupporterCount'] as num?)?.toInt() ?? 0,
    );
  }
}

class SosMapDetails {
  const SosMapDetails({
    required this.id,
    required this.requesterName,
    this.requesterPhoneNumber,
    this.requesterAvatarUrl,
    this.sosImageUrl,
  });

  final String id;
  final String requesterName;
  final String? requesterPhoneNumber;
  final String? requesterAvatarUrl;
  final String? sosImageUrl;

  factory SosMapDetails.fromApiJson(Map<String, Object?> json) => SosMapDetails(
    id: json['sosRequestId']! as String,
    requesterName: json['requesterName']! as String,
    requesterPhoneNumber: json['requesterPhoneNumber'] as String?,
    requesterAvatarUrl: json['requesterAvatarUrl'] as String?,
    sosImageUrl: json['sosImageUrl'] as String?,
  );
}

class SosTrackingSupporter {
  const SosTrackingSupporter({
    required this.rescueRequestId,
    required this.supporterUserId,
    required this.supporterName,
    required this.status,
    this.additionalRescueRequestId,
    this.supporterAvatarUrl,
    this.supporterPhoneNumber,
    this.respondedAt,
  });

  final String rescueRequestId;
  final String supporterUserId;
  final String? additionalRescueRequestId;
  final String supporterName;
  final String? supporterAvatarUrl;
  final String? supporterPhoneNumber;
  final String status;
  final DateTime? respondedAt;

  factory SosTrackingSupporter.fromApiJson(Map<String, Object?> json) =>
      SosTrackingSupporter(
        rescueRequestId: json['rescueRequestId']! as String,
        supporterUserId: json['supporterUserId']! as String,
        additionalRescueRequestId: json['additionalRescueRequestId'] as String?,
        supporterName: json['supporterName']! as String,
        supporterAvatarUrl: json['supporterAvatarUrl'] as String?,
        supporterPhoneNumber: json['supporterPhoneNumber'] as String?,
        status: json['status']! as String,
        respondedAt: DateTime.tryParse(json['respondedAt']?.toString() ?? ''),
      );
}

class SosTrackingAdditionalRescueRequest {
  const SosTrackingAdditionalRescueRequest({
    required this.id,
    required this.requestingRescueRequestId,
    required this.requestingSupporterUserId,
    required this.reason,
    required this.requestedSupporterCount,
    required this.acceptedSupporterCount,
    required this.status,
    required this.createdAt,
    required this.expiresAt,
    this.fulfilledAt,
  });

  final String id;
  final String requestingRescueRequestId;
  final String requestingSupporterUserId;
  final String reason;
  final int requestedSupporterCount;
  final int acceptedSupporterCount;
  final String status;
  final DateTime createdAt;
  final DateTime expiresAt;
  final DateTime? fulfilledAt;

  factory SosTrackingAdditionalRescueRequest.fromApiJson(
    Map<String, Object?> json,
  ) => SosTrackingAdditionalRescueRequest(
    id: json['additionalRescueRequestId']! as String,
    requestingRescueRequestId: json['requestingRescueRequestId']! as String,
    requestingSupporterUserId: json['requestingSupporterUserId']! as String,
    reason: json['reason']! as String,
    requestedSupporterCount: (json['requestedSupporterCount']! as num).toInt(),
    acceptedSupporterCount: (json['acceptedSupporterCount']! as num).toInt(),
    status: json['status']! as String,
    createdAt: DateTime.parse(json['createdAt']! as String).toUtc(),
    expiresAt: DateTime.parse(json['expiresAt']! as String).toUtc(),
    fulfilledAt: json['fulfilledAt'] is String
        ? DateTime.parse(json['fulfilledAt']! as String).toUtc()
        : null,
  );
}

class SosCompletionConfirmation {
  const SosCompletionConfirmation({
    required this.id,
    required this.initiatedByRescueRequestId,
    required this.attemptNumber,
    required this.status,
    required this.startedAt,
    required this.expiresAt,
    this.respondedAt,
  });

  final String id;
  final String initiatedByRescueRequestId;
  final int attemptNumber;
  final String status;
  final DateTime startedAt;
  final DateTime expiresAt;
  final DateTime? respondedAt;

  bool get isPending => status == 'pending';

  factory SosCompletionConfirmation.fromApiJson(Map<String, Object?> json) =>
      SosCompletionConfirmation(
        id: json['confirmationId']! as String,
        initiatedByRescueRequestId:
            json['initiatedByRescueRequestId']! as String,
        attemptNumber: (json['attemptNumber']! as num).toInt(),
        status: json['status']! as String,
        startedAt: DateTime.parse(json['startedAt']! as String).toUtc(),
        expiresAt: DateTime.parse(json['expiresAt']! as String).toUtc(),
        respondedAt: json['respondedAt'] is String
            ? DateTime.parse(json['respondedAt']! as String).toUtc()
            : null,
      );
}

class SosCompletionDecision {
  const SosCompletionDecision({
    required this.confirmationId,
    required this.sosRequestId,
    required this.sosStatus,
    required this.outcome,
    required this.respondedAt,
    required this.autoClosed,
  });

  final String confirmationId;
  final String sosRequestId;
  final String sosStatus;
  final String outcome;
  final DateTime respondedAt;
  final bool autoClosed;

  factory SosCompletionDecision.fromApiJson(Map<String, Object?> json) =>
      SosCompletionDecision(
        confirmationId: json['confirmationId']! as String,
        sosRequestId: json['sosRequestId']! as String,
        sosStatus: json['sosStatus']! as String,
        outcome: json['outcome']! as String,
        respondedAt: DateTime.parse(json['respondedAt']! as String).toUtc(),
        autoClosed: json['autoClosed'] == true,
      );
}

class SosTrackingSnapshot {
  const SosTrackingSnapshot({
    required this.sosRequestId,
    required this.supporters,
    this.acceptedSupporterCount = 0,
    this.additionalRescueRequests = const [],
    this.completionConfirmation,
  });

  final String sosRequestId;
  final List<SosTrackingSupporter> supporters;
  final int acceptedSupporterCount;
  final List<SosTrackingAdditionalRescueRequest> additionalRescueRequests;
  final SosCompletionConfirmation? completionConfirmation;

  factory SosTrackingSnapshot.fromApiJson(Map<String, Object?> json) {
    final supporters = json['supporters'];
    if (supporters is! List) {
      throw const FormatException('SOS tracking supporters must be a list.');
    }
    final additionalRequests = json['additionalRescueRequests'];
    if (additionalRequests != null && additionalRequests is! List) {
      throw const FormatException(
        'SOS tracking additional rescue requests must be a list.',
      );
    }
    return SosTrackingSnapshot(
      sosRequestId: json['sosRequestId']! as String,
      acceptedSupporterCount:
          (json['acceptedSupporterCount'] as num?)?.toInt() ?? 0,
      supporters: supporters
          .map(
            (item) => SosTrackingSupporter.fromApiJson(
              Map<String, Object?>.from(item as Map),
            ),
          )
          .toList(growable: false),
      additionalRescueRequests: (additionalRequests as List? ?? const [])
          .map(
            (item) => SosTrackingAdditionalRescueRequest.fromApiJson(
              Map<String, Object?>.from(item as Map),
            ),
          )
          .toList(growable: false),
      completionConfirmation: json['completionConfirmation'] is Map
          ? SosCompletionConfirmation.fromApiJson(
              Map<String, Object?>.from(json['completionConfirmation']! as Map),
            )
          : null,
    );
  }
}

class SosModel {
  const SosModel({
    required this.id,
    required this.ownerUserId,
    required this.status,
    required this.messageSnapshot,
    required this.settingsSnapshot,
    required this.latitude,
    required this.longitude,
    required this.locationCapturedAt,
    required this.dangerLevel,
    required this.createdAt,
    this.serverSosId,
    this.shortcutId,
    this.locationAccuracyM,
  });

  final String id;
  final String ownerUserId;
  final String? serverSosId;
  final String? shortcutId;
  final SosStatus status;
  final String messageSnapshot;
  final Map<String, Object?> settingsSnapshot;
  final double latitude;
  final double longitude;
  final double? locationAccuracyM;
  final DateTime locationCapturedAt;
  final String dangerLevel;
  final DateTime createdAt;

  Map<String, Object?> toLocalMap() => {
    'local_sos_id': id,
    'server_sos_id': serverSosId,
    'owner_user_id': ownerUserId,
    'shortcut_id': shortcutId,
    'sos_message': messageSnapshot,
    'settings_snapshot_json': jsonEncode(settingsSnapshot),
    'danger_level': dangerLevel,
    'latitude': latitude,
    'longitude': longitude,
    'accuracy_meters': locationAccuracyM,
    'location_captured_at': locationCapturedAt.toUtc().millisecondsSinceEpoch,
    'created_at': createdAt.toUtc().millisecondsSinceEpoch,
    'lifecycle_state': switch (status) {
      SosStatus.open => 'OPEN',
      SosStatus.cancelled => 'CANCELLED',
      SosStatus.completed => 'CLOSED',
    },
  };

  Map<String, Object?> toApiJson() => {
    'clientRequestId': id,
    'messageSnapshot': messageSnapshot,
    'settingsSnapshot': settingsSnapshot,
    'latitude': latitude,
    'longitude': longitude,
    'locationAccuracyM': locationAccuracyM,
    'locationCapturedAt': locationCapturedAt.toUtc().toIso8601String(),
    'dangerLevel': dangerLevel,
    'triggeredAt': createdAt.toUtc().toIso8601String(),
  };

  factory SosModel.fromLocalMap(Map<String, Object?> map) {
    return SosModel(
      id: map['local_sos_id']! as String,
      serverSosId: map['server_sos_id'] as String?,
      ownerUserId: map['owner_user_id']! as String,
      shortcutId: map['shortcut_id'] as String?,
      messageSnapshot: map['sos_message']! as String,
      settingsSnapshot: Map<String, Object?>.from(
        jsonDecode(map['settings_snapshot_json']! as String) as Map,
      ),
      dangerLevel: map['danger_level']! as String,
      latitude: (map['latitude']! as num).toDouble(),
      longitude: (map['longitude']! as num).toDouble(),
      locationAccuracyM: (map['accuracy_meters'] as num?)?.toDouble(),
      locationCapturedAt: _dateFromEpoch(map['location_captured_at']),
      createdAt: _dateFromEpoch(map['created_at']),
      status: switch (map['lifecycle_state']! as String) {
        'OPEN' => SosStatus.open,
        'CANCELLED' => SosStatus.cancelled,
        'CLOSED' => SosStatus.completed,
        final value => throw FormatException('Unknown SOS state: $value'),
      },
    );
  }

  static DateTime _dateFromEpoch(Object? value) {
    if (value is! int) {
      throw const FormatException('SOS timestamp must be an integer epoch.');
    }
    return DateTime.fromMillisecondsSinceEpoch(value, isUtc: true);
  }
}
