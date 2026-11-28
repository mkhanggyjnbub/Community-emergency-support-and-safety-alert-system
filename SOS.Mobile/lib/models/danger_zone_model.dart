import 'dart:math' as math;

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
    this.createdBy,
    this.expiresAt,
    this.verificationEligibleAt,
  });

  final String id;
  final String name;
  final String? description;
  final String? createdBy;
  final List<DangerZonePoint> boundary;
  final String riskLevel;
  final String status;
  final DateTime? updatedAt;
  final DateTime? expiresAt;
  final DateTime? verificationEligibleAt;

  bool isSafetyVerificationDue(DateTime now) =>
      verificationEligibleAt != null &&
      !now.isBefore(verificationEligibleAt!) &&
      expiresAt != null &&
      now.isBefore(expiresAt!);

  double distanceTo(double latitude, double longitude) {
    if (boundary.length < 3) return double.infinity;
    if (_contains(latitude, longitude)) return 0;
    final point = DangerZonePoint(latitude: latitude, longitude: longitude);
    var minimum = double.infinity;
    for (var index = 0; index < boundary.length; index++) {
      minimum = math.min(
        minimum,
        _distanceToSegmentMeters(
          point,
          boundary[index],
          boundary[(index + 1) % boundary.length],
        ),
      );
    }
    return minimum;
  }

  bool _contains(double latitude, double longitude) {
    var inside = false;
    for (
      var current = 0, previous = boundary.length - 1;
      current < boundary.length;
      previous = current++
    ) {
      final currentPoint = boundary[current];
      final previousPoint = boundary[previous];
      final intersects =
          (currentPoint.latitude > latitude) !=
              (previousPoint.latitude > latitude) &&
          longitude <
              (previousPoint.longitude - currentPoint.longitude) *
                      (latitude - currentPoint.latitude) /
                      (previousPoint.latitude - currentPoint.latitude) +
                  currentPoint.longitude;
      if (intersects) inside = !inside;
    }
    return inside;
  }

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
        createdBy: json['createdBy']?.toString(),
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
        verificationEligibleAt: DateTime.tryParse(
          (json['verificationEligibleAt'] ?? '').toString(),
        ),
      );
}

double _distanceToSegmentMeters(
  DangerZonePoint point,
  DangerZonePoint start,
  DangerZonePoint end,
) {
  const latitudeScale = 111320.0;
  final longitudeScale =
      latitudeScale * math.cos(point.latitude * math.pi / 180);
  final startX = (start.longitude - point.longitude) * longitudeScale;
  final startY = (start.latitude - point.latitude) * latitudeScale;
  final endX = (end.longitude - point.longitude) * longitudeScale;
  final endY = (end.latitude - point.latitude) * latitudeScale;
  final deltaX = endX - startX;
  final deltaY = endY - startY;
  final lengthSquared = deltaX * deltaX + deltaY * deltaY;
  final projection = lengthSquared == 0
      ? 0.0
      : (-(startX * deltaX + startY * deltaY) / lengthSquared).clamp(0.0, 1.0);
  return math.sqrt(
    math.pow(startX + projection * deltaX, 2) +
        math.pow(startY + projection * deltaY, 2),
  );
}

double _number(Object? value) => value is num
    ? value.toDouble()
    : double.tryParse(value?.toString() ?? '') ?? double.nan;
