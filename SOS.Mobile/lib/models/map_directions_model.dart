class RouteCoordinate {
  const RouteCoordinate({required this.latitude, required this.longitude});

  final double latitude;
  final double longitude;

  factory RouteCoordinate.fromList(List<Object?> values) {
    if (values.length < 2 || values[0] is! num || values[1] is! num) {
      throw const FormatException('Invalid route coordinate.');
    }
    return RouteCoordinate(
      longitude: (values[0] as num).toDouble(),
      latitude: (values[1] as num).toDouble(),
    );
  }
}

class MapDirectionStep {
  const MapDirectionStep({
    required this.instruction,
    required this.roadName,
    required this.distanceMeters,
    required this.durationSeconds,
  });

  final String instruction;
  final String roadName;
  final double distanceMeters;
  final double durationSeconds;

  factory MapDirectionStep.fromJson(Map<String, Object?> json) {
    final distance = json['distanceMeters'];
    final duration = json['durationSeconds'];
    if (distance is! num || duration is! num) {
      throw const FormatException('Invalid direction step.');
    }
    return MapDirectionStep(
      instruction: json['instruction'] as String? ?? '',
      roadName: json['roadName'] as String? ?? '',
      distanceMeters: distance.toDouble(),
      durationSeconds: duration.toDouble(),
    );
  }
}

class MapDirectionsPlan {
  const MapDirectionsPlan({
    required this.coordinates,
    required this.distanceMeters,
    required this.durationSeconds,
    required this.estimatedArrivalAt,
    required this.steps,
    this.routeId,
    this.recommendationReason,
    this.riskAssessment,
  });

  final List<RouteCoordinate> coordinates;
  final double distanceMeters;
  final double durationSeconds;
  final DateTime estimatedArrivalAt;
  final List<MapDirectionStep> steps;
  final String? routeId;
  final String? recommendationReason;
  final MapRouteRiskAssessment? riskAssessment;

  factory MapDirectionsPlan.fromJson(Map<String, Object?> json) {
    final geometry = json['geometry'];
    final distance = json['distanceMeters'];
    final duration = json['durationSeconds'];
    final arrival = json['estimatedArrivalAt'];
    final stepsJson = json['steps'];
    if (geometry is! Map ||
        geometry['coordinates'] is! List ||
        distance is! num ||
        duration is! num ||
        arrival is! String ||
        stepsJson is! List) {
      throw const FormatException('Invalid directions response.');
    }

    final coordinates = (geometry['coordinates'] as List)
        .map((item) => RouteCoordinate.fromList((item as List).cast<Object?>()))
        .toList(growable: false);
    if (coordinates.length < 2) {
      throw const FormatException('Invalid route geometry.');
    }

    return MapDirectionsPlan(
      coordinates: coordinates,
      distanceMeters: distance.toDouble(),
      durationSeconds: duration.toDouble(),
      estimatedArrivalAt: DateTime.parse(arrival),
      steps: stepsJson
          .map(
            (item) => MapDirectionStep.fromJson(
              (item as Map).map(
                (key, value) => MapEntry(key.toString(), value),
              ),
            ),
          )
          .toList(growable: false),
    );
  }

  factory MapDirectionsPlan.fromSafeDirectionsJson(Map<String, Object?> json) {
    final routesJson = json['routes'];
    final recommendedRouteId = json['recommendedRouteId']?.toString();
    if (routesJson is! List || routesJson.isEmpty) {
      throw const FormatException('Invalid safe directions response.');
    }
    final candidates = routesJson
        .whereType<Map>()
        .map(
          (item) => item.map(
            (key, value) => MapEntry(key.toString(), value as Object?),
          ),
        )
        .toList(growable: false);
    final selected = candidates.cast<Map<String, Object?>>().firstWhere(
      (item) =>
          item['routeId']?.toString() == recommendedRouteId ||
          item['isRecommended'] == true,
      orElse: () => candidates.first,
    );
    final routeJson = selected['route'];
    final riskJson = selected['riskAssessment'];
    if (routeJson is! Map || riskJson is! Map) {
      throw const FormatException('Invalid safe route candidate.');
    }
    final route = MapDirectionsPlan.fromJson(
      routeJson.map((key, value) => MapEntry(key.toString(), value as Object?)),
    );
    return MapDirectionsPlan(
      coordinates: route.coordinates,
      distanceMeters: route.distanceMeters,
      durationSeconds: route.durationSeconds,
      estimatedArrivalAt: route.estimatedArrivalAt,
      steps: route.steps,
      routeId: selected['routeId']?.toString(),
      recommendationReason: json['recommendationReason']?.toString(),
      riskAssessment: MapRouteRiskAssessment.fromJson(
        riskJson.map(
          (key, value) => MapEntry(key.toString(), value as Object?),
        ),
      ),
    );
  }
}

class MapRouteRiskAssessment {
  const MapRouteRiskAssessment({
    required this.score,
    required this.level,
    required this.warnings,
  });

  final double score;
  final String level;
  final List<MapRouteRiskWarning> warnings;

  factory MapRouteRiskAssessment.fromJson(Map<String, Object?> json) {
    final warningsJson = json['warnings'];
    return MapRouteRiskAssessment(
      score: (json['riskScore'] as num?)?.toDouble() ?? 0,
      level: json['riskLevel']?.toString().toLowerCase() ?? 'low',
      warnings: warningsJson is List
          ? warningsJson
                .whereType<Map>()
                .map(
                  (item) => MapRouteRiskWarning.fromJson(
                    item.map(
                      (key, value) =>
                          MapEntry(key.toString(), value as Object?),
                    ),
                  ),
                )
                .toList(growable: false)
          : const [],
    );
  }
}

class MapRouteRiskWarning {
  const MapRouteRiskWarning({
    required this.type,
    required this.targetId,
    required this.name,
    required this.severity,
    required this.message,
    this.distanceMeters,
    this.overlapMeters,
  });

  final String type;
  final String targetId;
  final String name;
  final String severity;
  final String message;
  final double? distanceMeters;
  final double? overlapMeters;

  factory MapRouteRiskWarning.fromJson(Map<String, Object?> json) =>
      MapRouteRiskWarning(
        type: json['type']?.toString() ?? 'hazard',
        targetId: json['targetId']?.toString() ?? '',
        name: json['name']?.toString() ?? 'Reported hazard',
        severity: json['severity']?.toString().toLowerCase() ?? 'unknown',
        message:
            json['message']?.toString() ??
            'This route is exposed to a reported hazard.',
        distanceMeters: (json['distanceMeters'] as num?)?.toDouble(),
        overlapMeters: (json['overlapMeters'] as num?)?.toDouble(),
      );
}
