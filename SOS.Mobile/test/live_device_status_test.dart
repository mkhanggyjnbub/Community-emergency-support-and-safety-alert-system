import 'package:community_emergency_sos/models/live_device_status.dart';
import 'package:community_emergency_sos/models/safety_circle_model.dart';
import 'package:community_emergency_sos/utils/live_location_presentation.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  final now = DateTime.utc(2026, 11, 12, 12);
  Map<String, dynamic> sample({String network = 'wifi'}) => {
    'capturedAt': now.toIso8601String(),
    'batteryPercentage': 65,
    'networkType': network,
  };

  test('device status keeps only battery percentage and network type', () {
    final status = LiveDeviceStatus.fromJson(sample());
    expect(status.batteryPercentage, 65);
    expect(status.networkType, 'wifi');
    expect(
      status.toJson().keys,
      unorderedEquals(['capturedAt', 'batteryPercentage', 'networkType']),
    );
  });

  test('invalid battery is unavailable while network type is preserved', () {
    final status = LiveDeviceStatus.fromJson({
      ...sample(network: 'mobile'),
      'batteryPercentage': 101,
    });
    expect(status.batteryPercentage, isNull);
    expect(status.networkType, 'mobile');
  });

  test(
    'device and location freshness respect their timestamps and session expiry',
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

  test('legacy payload works and invalid speed is unavailable', () {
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
