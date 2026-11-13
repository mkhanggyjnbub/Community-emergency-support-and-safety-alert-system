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

class SosTrackingSupporter {
  const SosTrackingSupporter({
    required this.rescueRequestId,
    required this.supporterUserId,
    required this.supporterName,
    required this.status,
    this.supporterAvatarUrl,
    this.supporterPhoneNumber,
  });

  final String rescueRequestId;
  final String supporterUserId;
  final String supporterName;
  final String? supporterAvatarUrl;
  final String? supporterPhoneNumber;
  final String status;

  factory SosTrackingSupporter.fromApiJson(Map<String, Object?> json) =>
      SosTrackingSupporter(
        rescueRequestId: json['rescueRequestId']! as String,
        supporterUserId: json['supporterUserId']! as String,
        supporterName: json['supporterName']! as String,
        supporterAvatarUrl: json['supporterAvatarUrl'] as String?,
        supporterPhoneNumber: json['supporterPhoneNumber'] as String?,
        status: json['status']! as String,
      );
}

class SosTrackingSnapshot {
  const SosTrackingSnapshot({
    required this.sosRequestId,
    required this.supporters,
  });

  final String sosRequestId;
  final List<SosTrackingSupporter> supporters;

  factory SosTrackingSnapshot.fromApiJson(Map<String, Object?> json) {
    final supporters = json['supporters'];
    if (supporters is! List) {
      throw const FormatException('SOS tracking supporters must be a list.');
    }
    return SosTrackingSnapshot(
      sosRequestId: json['sosRequestId']! as String,
      supporters: supporters
          .map(
            (item) => SosTrackingSupporter.fromApiJson(
              Map<String, Object?>.from(item as Map),
            ),
          )
          .toList(growable: false),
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
