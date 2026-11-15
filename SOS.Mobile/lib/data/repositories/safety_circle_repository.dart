import 'package:geolocator/geolocator.dart';

import '../../models/safety_circle_model.dart';
import '../../models/live_device_status.dart';
import '../remote/safety_circle_api.dart';
import 'remote_failure.dart';

abstract interface class SafetyCircleRepository {
  Future<OwnSafetyCircle> getOwnCircle();
  Future<List<SafetyCircleMembership>> getMemberships();
  Future<SafetyCircleMemberPreview> previewCode(String code);
  Future<void> addMemberByCode(String code);
  Future<SafetyCircleJoinPreview> getJoinPreview(String code);
  Future<void> requestToJoin(String code);
  Future<void> updateName(String memberId, String name);
  Future<void> deleteMember(String memberId);
  Future<void> reviewRequest(String memberId, bool approve);
  Future<LiveLocationStatus> getStatus();
  Future<List<CircleLiveLocation>> getLiveLocations();
  Future<LiveLocationStatus> start(
    Position position,
    String duration, {
    LiveDeviceStatus? device,
  });
  Future<LiveLocationStatus> update(
    Position position, {
    LiveDeviceStatus? device,
  });
  Future<void> stop();
  Future<bool> updateConsent(String circleId, bool consent);
}

class RemoteSafetyCircleRepository implements SafetyCircleRepository {
  const RemoteSafetyCircleRepository(this._api);
  final SafetyCircleApi _api;

  @override
  Future<OwnSafetyCircle> getOwnCircle() async => guardRemoteRequest(
    () async => OwnSafetyCircle.fromJson(_object(await _api.getOverview())),
  );

  @override
  Future<List<SafetyCircleMembership>> getMemberships() async =>
      guardRemoteRequest(() async {
        final memberships = (await _api.getMemberships() as List)
            .map((item) => SafetyCircleMembership.fromJson(_object(item)))
            .toList();
        if (memberships.map((item) => item.id).toSet().length !=
            memberships.length) {
          throw const FormatException('Duplicate Safety Circle membership.');
        }
        return memberships;
      });

  @override
  Future<SafetyCircleMemberPreview> previewCode(String code) async =>
      guardRemoteRequest(
        () async => SafetyCircleMemberPreview.fromJson(
          _object(await _api.previewCode(code)),
        ),
      );

  @override
  Future<void> addMemberByCode(String code) async {
    await guardRemoteRequest(() => _api.addMemberByCode(code));
  }

  @override
  Future<SafetyCircleJoinPreview> getJoinPreview(String code) async =>
      guardRemoteRequest(
        () async => SafetyCircleJoinPreview.fromJson(
          _object(await _api.getJoinPreview(code)),
        ),
      );

  @override
  Future<void> requestToJoin(String code) async {
    await guardRemoteRequest(() => _api.requestToJoin(code));
  }

  @override
  Future<void> updateName(String memberId, String name) async {
    await guardRemoteRequest(() => _api.updateName(memberId, name));
  }

  @override
  Future<void> deleteMember(String memberId) =>
      guardRemoteRequest(() => _api.deleteMember(memberId));

  @override
  Future<void> reviewRequest(String memberId, bool approve) =>
      guardRemoteRequest(() => _api.reviewRequest(memberId, approve));

  @override
  Future<LiveLocationStatus> getStatus() async => guardRemoteRequest(
    () async => LiveLocationStatus.fromJson(_object(await _api.getStatus())),
  );

  @override
  Future<List<CircleLiveLocation>> getLiveLocations() async =>
      guardRemoteRequest(
        () async => (await _api.getLiveLocations() as List)
            .map((item) => CircleLiveLocation.fromJson(_object(item)))
            .toList(),
      );

  @override
  Future<LiveLocationStatus> start(
    Position position,
    String duration, {
    LiveDeviceStatus? device,
  }) async {
    return guardRemoteRequest(() async {
      final response = _object(
        await _api.start({..._sample(position, device), 'duration': duration}),
      );
      return LiveLocationStatus(
        active: true,
        expiresAt: DateTime.tryParse((response['expiresAt'] ?? '').toString()),
        lastCapturedAt: DateTime.parse(response['capturedAt'].toString()),
      );
    });
  }

  @override
  Future<LiveLocationStatus> update(
    Position position, {
    LiveDeviceStatus? device,
  }) async {
    return guardRemoteRequest(() async {
      final response = _object(await _api.update(_sample(position, device)));
      return LiveLocationStatus(
        active: true,
        expiresAt: DateTime.tryParse((response['expiresAt'] ?? '').toString()),
        lastCapturedAt: DateTime.parse(response['capturedAt'].toString()),
      );
    });
  }

  @override
  Future<void> stop() => guardRemoteRequest(_api.stop);

  @override
  Future<bool> updateConsent(String circleId, bool consent) async =>
      guardRemoteRequest(
        () async =>
            _object(
              await _api.updateConsent(circleId, consent),
            )['locationSharingConsent'] ==
            true,
      );

  static Map<String, Object?> _sample(
    Position position,
    LiveDeviceStatus? device,
  ) => {
    'latitude': position.latitude,
    'longitude': position.longitude,
    'accuracy': position.accuracy,
    'speed':
        position.speed.isFinite &&
            position.speed >= 0 &&
            position.speedAccuracy.isFinite &&
            position.speedAccuracy > 0
        ? position.speed
        : null,
    'device': device?.toJson(),
    'capturedAt': position.timestamp.toUtc().toIso8601String(),
  };

  static Map<String, dynamic> _object(Object? value) =>
      Map<String, dynamic>.from(value as Map);
}
