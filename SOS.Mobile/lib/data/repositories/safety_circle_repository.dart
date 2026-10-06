import 'package:geolocator/geolocator.dart';

import '../../models/safety_circle_model.dart';
import '../remote/safety_circle_api.dart';

abstract interface class SafetyCircleRepository {
  Future<OwnSafetyCircle> getOwnCircle();
  Future<List<SafetyCircleMembership>> getMemberships();
  Future<LiveLocationStatus> getStatus();
  Future<List<CircleLiveLocation>> getLiveLocations();
  Future<LiveLocationStatus> start(Position position, String duration);
  Future<LiveLocationStatus> update(Position position);
  Future<void> stop();
  Future<bool> updateConsent(String circleId, bool consent);
}

class RemoteSafetyCircleRepository implements SafetyCircleRepository {
  const RemoteSafetyCircleRepository(this._api);
  final SafetyCircleApi _api;

  @override
  Future<OwnSafetyCircle> getOwnCircle() async =>
      OwnSafetyCircle.fromJson(_object(await _api.getOverview()));

  @override
  Future<List<SafetyCircleMembership>> getMemberships() async =>
      (await _api.getMemberships() as List).map((item) =>
          SafetyCircleMembership.fromJson(_object(item))).toList();

  @override
  Future<LiveLocationStatus> getStatus() async =>
      LiveLocationStatus.fromJson(_object(await _api.getStatus()));

  @override
  Future<List<CircleLiveLocation>> getLiveLocations() async =>
      (await _api.getLiveLocations() as List).map((item) =>
          CircleLiveLocation.fromJson(_object(item))).toList();

  @override
  Future<LiveLocationStatus> start(Position position, String duration) async {
    final response = _object(await _api.start({..._sample(position), 'duration': duration}));
    return LiveLocationStatus(active: true,
      expiresAt: DateTime.tryParse((response['expiresAt'] ?? '').toString()),
      lastCapturedAt: DateTime.parse(response['capturedAt'].toString()));
  }

  @override
  Future<LiveLocationStatus> update(Position position) async {
    final response = _object(await _api.update(_sample(position)));
    return LiveLocationStatus(active: true,
      expiresAt: DateTime.tryParse((response['expiresAt'] ?? '').toString()),
      lastCapturedAt: DateTime.parse(response['capturedAt'].toString()));
  }

  @override
  Future<void> stop() => _api.stop();

  @override
  Future<bool> updateConsent(String circleId, bool consent) async =>
      _object(await _api.updateConsent(circleId, consent))['locationSharingConsent'] == true;

  static Map<String, Object?> _sample(Position position) => {
    'latitude': position.latitude,
    'longitude': position.longitude,
    'accuracy': position.accuracy,
    'capturedAt': position.timestamp.toUtc().toIso8601String(),
  };

  static Map<String, dynamic> _object(Object? value) =>
      Map<String, dynamic>.from(value as Map);
}
