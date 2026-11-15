class NearbyDangerAlert {
  const NearbyDangerAlert({
    required this.targetType,
    required this.targetId,
    required this.name,
    required this.riskLevel,
    required this.distanceMeters,
    this.description,
  });

  final String targetType;
  final String targetId;
  final String name;
  final String? description;
  final String riskLevel;
  final double distanceMeters;

  String get key => '$targetType:$targetId';

  String get typeLabel => switch (targetType) {
    'checkpoint' => 'checkpoint',
    'dangerous_route' => 'dangerous route',
    'danger_zone' => 'danger zone',
    _ => 'dangerous area',
  };
}
