class LiveDeviceStatus {
  const LiveDeviceStatus({
    required this.capturedAt,
    this.batteryPercentage,
    this.isCharging,
    this.networkType,
    this.wifiSsidConsent = false,
    this.wifiSsid,
    this.wifiSsidStatus = 'unavailable',
  });

  final DateTime capturedAt;
  final int? batteryPercentage;
  final bool? isCharging;
  final String? networkType;
  final bool wifiSsidConsent;
  final String? wifiSsid;
  final String wifiSsidStatus;

  bool isFresh(DateTime now) =>
      !capturedAt.isAfter(now.add(const Duration(seconds: 5))) &&
      now.difference(capturedAt) < const Duration(seconds: 30);

  Map<String, Object?> toJson() => {
    'capturedAt': capturedAt.toUtc().toIso8601String(),
    'batteryPercentage': batteryPercentage,
    'isCharging': isCharging,
    'networkType': networkType,
    'wifiSsidConsent': wifiSsidConsent,
    'wifiSsid': wifiSsidConsent && networkType == 'wifi' ? wifiSsid : null,
    'wifiSsidStatus': wifiSsidConsent ? wifiSsidStatus : 'notShared',
  };

  factory LiveDeviceStatus.fromJson(Map<String, dynamic> json) {
    final consent = json['wifiSsidConsent'] == true;
    final battery = (json['batteryPercentage'] as num?)?.toInt();
    return LiveDeviceStatus(
      capturedAt: DateTime.parse(json['capturedAt'].toString()),
      batteryPercentage: battery != null && battery >= 0 && battery <= 100
          ? battery
          : null,
      isCharging: json['isCharging'] as bool?,
      networkType: json['networkType'] as String?,
      wifiSsidConsent: consent,
      wifiSsid: consent && json['networkType'] == 'wifi'
          ? json['wifiSsid'] as String?
          : null,
      wifiSsidStatus: consent
          ? (json['wifiSsidStatus'] as String? ?? 'unavailable')
          : 'notShared',
    );
  }
}
