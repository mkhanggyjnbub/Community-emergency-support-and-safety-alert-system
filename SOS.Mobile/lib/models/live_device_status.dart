class LiveDeviceStatus {
  const LiveDeviceStatus({
    required this.capturedAt,
    this.batteryPercentage,
    this.networkType,
  });

  final DateTime capturedAt;
  final int? batteryPercentage;
  final String? networkType;

  bool isFresh(DateTime now) =>
      !capturedAt.isAfter(now.add(const Duration(seconds: 5))) &&
      now.difference(capturedAt) < const Duration(seconds: 30);

  Map<String, Object?> toJson() => {
    'capturedAt': capturedAt.toUtc().toIso8601String(),
    'batteryPercentage': batteryPercentage,
    'networkType': networkType,
  };

  factory LiveDeviceStatus.fromJson(Map<String, dynamic> json) {
    final battery = (json['batteryPercentage'] as num?)?.toInt();
    return LiveDeviceStatus(
      capturedAt: DateTime.parse(json['capturedAt'].toString()),
      batteryPercentage: battery != null && battery >= 0 && battery <= 100
          ? battery
          : null,
      networkType: json['networkType'] as String?,
    );
  }
}
