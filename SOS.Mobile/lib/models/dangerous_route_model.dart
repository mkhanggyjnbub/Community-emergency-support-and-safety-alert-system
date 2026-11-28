import 'dart:math' as math;

class DangerousRoutePoint {
  const DangerousRoutePoint({required this.latitude, required this.longitude});

  factory DangerousRoutePoint.fromJson(Map<String, Object?> json) =>
      DangerousRoutePoint(
        latitude: (json['latitude'] as num?)?.toDouble() ?? double.nan,
        longitude: (json['longitude'] as num?)?.toDouble() ?? double.nan,
      );

  final double latitude;
  final double longitude;

  Map<String, Object?> toJson() => {
    'latitude': latitude,
    'longitude': longitude,
  };
}

class DangerousRouteModel {
  const DangerousRouteModel({
    required this.id,
    required this.name,
    required this.startLatitude,
    required this.startLongitude,
    required this.endLatitude,
    required this.endLongitude,
    required this.riskLevel,
    required this.status,
    required this.createdAt,
    this.description,
    this.imageUrl,
    this.pathCoordinates = const [],
    this.createdBy,
    this.isOwnedByCurrentUser = false,
    this.pendingChangeType,
    this.pendingChangeStatus,
    this.updatedAt,
    this.expiresAt,
    this.visibility = 'public',
    this.verificationEligibleAt,
  });

  factory DangerousRouteModel.fromJson(
    Map<String, Object?> json,
  ) => DangerousRouteModel(
    id: json['routeId'] as String? ?? '',
    name: json['routeName'] as String? ?? '',
    description: json['description'] as String?,
    imageUrl: json['imageUrl'] as String?,
    pathCoordinates:
        (json['pathCoordinates'] as List?)
            ?.whereType<Map>()
            .map(
              (point) => DangerousRoutePoint.fromJson(
                point.map((key, value) => MapEntry(key.toString(), value)),
              ),
            )
            .toList(growable: false) ??
        const [],
    startLatitude: (json['startLatitude'] as num?)?.toDouble() ?? double.nan,
    startLongitude: (json['startLongitude'] as num?)?.toDouble() ?? double.nan,
    endLatitude: (json['endLatitude'] as num?)?.toDouble() ?? double.nan,
    endLongitude: (json['endLongitude'] as num?)?.toDouble() ?? double.nan,
    riskLevel: json['riskLevel'] as String? ?? 'unknown',
    status: json['status'] as String? ?? '',
    createdBy: json['createdBy'] as String?,
    isOwnedByCurrentUser: json['isOwnedByCurrentUser'] as bool? ?? false,
    pendingChangeType: json['pendingChangeType'] as String?,
    pendingChangeStatus: json['pendingChangeStatus'] as String?,
    createdAt:
        DateTime.tryParse(json['createdAt'] as String? ?? '') ??
        DateTime.fromMillisecondsSinceEpoch(0),
    updatedAt: DateTime.tryParse(json['updatedAt'] as String? ?? ''),
    expiresAt: DateTime.tryParse(json['expiresAt'] as String? ?? ''),
    visibility: json['visibility'] as String? ?? 'public',
    verificationEligibleAt: DateTime.tryParse(
      json['verificationEligibleAt'] as String? ?? '',
    ),
  );

  final String id;
  final String name;
  final String? description;
  final String? imageUrl;
  final List<DangerousRoutePoint> pathCoordinates;
  final double startLatitude;
  final double startLongitude;
  final double endLatitude;
  final double endLongitude;
  final String riskLevel;
  final String status;
  final String? createdBy;
  final bool isOwnedByCurrentUser;
  final String? pendingChangeType;
  final String? pendingChangeStatus;
  final DateTime createdAt;
  final DateTime? updatedAt;
  final DateTime? expiresAt;
  final String visibility;
  final DateTime? verificationEligibleAt;

  bool isSafetyVerificationDue(DateTime now) =>
      verificationEligibleAt != null &&
      !now.isBefore(verificationEligibleAt!) &&
      expiresAt != null &&
      now.isBefore(expiresAt!);

  bool get hasValidCoordinates =>
      _valid(startLatitude, startLongitude) &&
      _valid(endLatitude, endLongitude) &&
      (startLatitude != endLatitude || startLongitude != endLongitude);

  List<DangerousRoutePoint> get displayPath => pathCoordinates.length >= 2
      ? pathCoordinates
      : [
          DangerousRoutePoint(
            latitude: startLatitude,
            longitude: startLongitude,
          ),
          DangerousRoutePoint(latitude: endLatitude, longitude: endLongitude),
        ];

  bool overlaps(DangerousRouteModel other, {double toleranceMeters = 12}) {
    if (id == other.id) return true;
    final first = displayPath;
    final second = other.displayPath;
    return _closePointCount(first, second, toleranceMeters) >= 2 ||
        _closePointCount(second, first, toleranceMeters) >= 2;
  }

  double distanceTo(double latitude, double longitude) {
    final path = displayPath;
    final point = DangerousRoutePoint(latitude: latitude, longitude: longitude);
    var minimum = double.infinity;
    for (var index = 0; index < path.length - 1; index++) {
      minimum = math.min(
        minimum,
        _distanceToSegmentMeters(point, path[index], path[index + 1]),
      );
    }
    return minimum;
  }

  static int _closePointCount(
    List<DangerousRoutePoint> points,
    List<DangerousRoutePoint> path,
    double toleranceMeters,
  ) {
    var count = 0;
    for (final point in points) {
      for (var index = 0; index < path.length - 1; index++) {
        if (_distanceToSegmentMeters(point, path[index], path[index + 1]) <=
            toleranceMeters) {
          count++;
          break;
        }
      }
      if (count >= 2) return count;
    }
    return count;
  }

  static double _distanceToSegmentMeters(
    DangerousRoutePoint point,
    DangerousRoutePoint start,
    DangerousRoutePoint end,
  ) {
    final longitudeScale =
        111320 * math.cos(point.latitude * math.pi / 180).abs();
    const latitudeScale = 110540.0;
    final startX = (start.longitude - point.longitude) * longitudeScale;
    final startY = (start.latitude - point.latitude) * latitudeScale;
    final endX = (end.longitude - point.longitude) * longitudeScale;
    final endY = (end.latitude - point.latitude) * latitudeScale;
    final deltaX = endX - startX;
    final deltaY = endY - startY;
    final lengthSquared = deltaX * deltaX + deltaY * deltaY;
    if (lengthSquared == 0) return math.sqrt(startX * startX + startY * startY);
    final projection = (-(startX * deltaX + startY * deltaY) / lengthSquared)
        .clamp(0.0, 1.0);
    final closestX = startX + projection * deltaX;
    final closestY = startY + projection * deltaY;
    return math.sqrt(closestX * closestX + closestY * closestY);
  }

  static bool _valid(double latitude, double longitude) =>
      latitude.isFinite &&
      latitude >= -90 &&
      latitude <= 90 &&
      longitude.isFinite &&
      longitude >= -180 &&
      longitude <= 180;
}

class CreateDangerousRouteInput {
  const CreateDangerousRouteInput({
    required this.name,
    required this.startLatitude,
    required this.startLongitude,
    required this.endLatitude,
    required this.endLongitude,
    required this.riskLevel,
    this.description,
    this.imagePath,
    this.pathCoordinates = const [],
    this.expiresAt,
    this.visibility = 'public',
  });

  final String name;
  final String? description;
  final String? imagePath;
  final List<DangerousRoutePoint> pathCoordinates;
  final double startLatitude;
  final double startLongitude;
  final double endLatitude;
  final double endLongitude;
  final String riskLevel;
  final DateTime? expiresAt;
  final String visibility;

  Map<String, Object?> toJson() => {
    'routeName': name,
    'description': description,
    'startLatitude': startLatitude,
    'startLongitude': startLongitude,
    'endLatitude': endLatitude,
    'endLongitude': endLongitude,
    'riskLevel': riskLevel,
    'expiresAt': expiresAt?.toUtc().toIso8601String(),
    'visibility': visibility,
    'pathCoordinates': pathCoordinates
        .map((point) => point.toJson())
        .toList(growable: false),
  };
}

class DangerousRouteChangeRequestModel {
  const DangerousRouteChangeRequestModel({
    required this.id,
    required this.requestType,
    required this.status,
    required this.route,
  });

  factory DangerousRouteChangeRequestModel.fromJson(
    Map<String, Object?> json,
  ) => DangerousRouteChangeRequestModel(
    id: json['changeRequestId'] as String? ?? '',
    requestType: json['requestType'] as String? ?? '',
    status: json['status'] as String? ?? '',
    route: DangerousRouteModel.fromJson(
      (json['route'] as Map?)?.map(
            (key, value) => MapEntry(key.toString(), value),
          ) ??
          const <String, Object?>{},
    ),
  );

  final String id;
  final String requestType;
  final String status;
  final DangerousRouteModel route;
}
