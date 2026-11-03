class DangerZonePoint {
  const DangerZonePoint({required this.latitude, required this.longitude});

  final double latitude;
  final double longitude;

  factory DangerZonePoint.fromJson(Map<String, Object?> json) =>
      DangerZonePoint(
        latitude: _number(json['latitude']),
        longitude: _number(json['longitude']),
      );
}

class DangerZoneModel {
  const DangerZoneModel({
    required this.id,
    required this.name,
    required this.boundary,
    required this.riskLevel,
    required this.status,
    required this.updatedAt,
    this.description,
    this.expiresAt,
  });

  final String id;
  final String name;
  final String? description;
  final List<DangerZonePoint> boundary;
  final String riskLevel;
  final String status;
  final DateTime? updatedAt;
  final DateTime? expiresAt;

  bool get hasValidBoundary =>
      boundary.length >= 4 &&
      boundary.every(
        (point) =>
            point.latitude >= -90 &&
            point.latitude <= 90 &&
            point.longitude >= -180 &&
            point.longitude <= 180,
      );

  factory DangerZoneModel.fromJson(Map<String, Object?> json) =>
      DangerZoneModel(
        id: (json['zoneId'] ?? '').toString(),
        name: (json['zoneName'] ?? '').toString(),
        description: json['description']?.toString(),
        boundary:
            (json['boundary'] is List ? json['boundary'] as List : const [])
                .whereType<Map>()
                .map(
                  (item) => DangerZonePoint.fromJson(
                    item.map((key, value) => MapEntry(key.toString(), value)),
                  ),
                )
                .toList(growable: false),
        riskLevel: (json['riskLevel'] ?? 'unknown').toString(),
        status: (json['status'] ?? 'approved').toString(),
        updatedAt: DateTime.tryParse((json['updatedAt'] ?? '').toString()),
        expiresAt: DateTime.tryParse((json['expiresAt'] ?? '').toString()),
      );
}

double _number(Object? value) => value is num
    ? value.toDouble()
    : double.tryParse(value?.toString() ?? '') ?? double.nan;
