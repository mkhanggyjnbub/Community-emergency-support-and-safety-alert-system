import 'package:community_emergency_sos/models/live_device_status.dart';
import 'package:community_emergency_sos/models/safety_circle_model.dart';
import 'package:community_emergency_sos/utils/live_location_presentation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "device status keeps only battery percentage and network type": "[UT418-02] LiveDeviceStatus_OnlyBatteryPercentageAndNetworkType_KeepsOnlyBatteryPercentageAndNetworkType",
  "invalid battery is unavailable while network type is preserved": "[UT418-03] LiveDeviceStatus_InvalidBatteryIsUnavailableWhileNetworkTypeIsPreserved_InvalidBatteryIsUnavailableWhileNetworkTypeIsPreserved",
  "device and location freshness respect their timestamps and session expiry": "[UT418-01] LiveDeviceStatus_DeviceAndLocationFreshnessRespectTheirTimestampsAndSessionExpiry_DeviceAndLocationFreshnessRespectTheirTimestampsAndSessionExpiry",
  "legacy payload works and invalid speed is unavailable": "[UT418-04] LiveDeviceStatus_LegacyPayloadWorksAndInvalidSpeedIsUnavailable_LegacyPayloadWorksAndInvalidSpeedIsUnavailable"
};


void main() {
  final now = DateTime.utc(2026, 11, 12, 12);
  Map<String, dynamic> sample({String network = 'wifi'}) => {
    'capturedAt': now.toIso8601String(),
    'batteryPercentage': 65,
    'networkType': network,
  };

  test(reportCaseTitle('device status keeps only battery percentage and network type', reportTitles), () {
    final status = LiveDeviceStatus.fromJson(sample());
    expect(status.batteryPercentage, 65);
    expect(status.networkType, 'wifi');
    expect(
      status.toJson().keys,
      unorderedEquals(['capturedAt', 'batteryPercentage', 'networkType']),
    );
  });

  test(reportCaseTitle('invalid battery is unavailable while network type is preserved', reportTitles), () {
    final status = LiveDeviceStatus.fromJson({
      ...sample(network: 'mobile'),
      'batteryPercentage': 101,
    });
    expect(status.batteryPercentage, isNull);
    expect(status.networkType, 'mobile');
  });

  test(
    reportCaseTitle('device and location freshness respect their timestamps and session expiry', reportTitles),
    () {
      final status = LiveDeviceStatus.fromJson(sample());
      expect(status.isFresh(now.add(const Duration(seconds: 29))), isTrue);
      expect(status.isFresh(now.add(const Duration(seconds: 30))), isFalse);
      final location = CircleLiveLocation(
        circleId: 'circle',
        userId: 'member',
        name: 'Member',
        latitude: 10,
        longitude: 106,
        capturedAt: now,
        freshUntil: now.add(const Duration(seconds: 30)),
        expiresAt: now,
      );
      expect(isLiveLocation(location, now: now), isFalse);
    },
  );

  test(reportCaseTitle('legacy payload works and invalid speed is unavailable', reportTitles), () {
    final json = <String, dynamic>{
      'circleId': 'circle',
      'userId': 'member',
      'displayName': 'Member',
      'latitude': 10,
      'longitude': 106,
      'capturedAt': now.toIso8601String(),
      'freshUntil': now.add(const Duration(seconds: 30)).toIso8601String(),
    };
    expect(CircleLiveLocation.fromJson(json).device, isNull);
    expect(CircleLiveLocation.fromJson({...json, 'speed': -1}).speed, isNull);
    expect(CircleLiveLocation.fromJson({...json, 'speed': 3}).speed, 3);
  });
}
