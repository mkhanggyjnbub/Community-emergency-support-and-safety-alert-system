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
  });

  final List<RouteCoordinate> coordinates;
  final double distanceMeters;
  final double durationSeconds;
  final DateTime estimatedArrivalAt;
  final List<MapDirectionStep> steps;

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
}
