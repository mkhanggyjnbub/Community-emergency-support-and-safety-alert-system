import 'live_device_status.dart';

String _circleString(Object? value) {
  if (value is! String || value.trim().isEmpty) {
    throw const FormatException('Incomplete Safety Circle snapshot.');
  }
  return value;
}

List<CirclePerson> _circlePeople(Object? value) {
  final people = (value as List)
      .map(
        (item) => CirclePerson.fromJson(Map<String, dynamic>.from(item as Map)),
      )
      .toList();
  if (people.map((person) => person.id).toSet().length != people.length) {
    throw const FormatException('Duplicate Safety Circle member.');
  }
  return people;
}

class CirclePerson {
  const CirclePerson({
    required this.id,
    required this.name,
    this.status = '',
    this.memberId,
    this.evocativeName,
    this.userType = '',
    this.phoneNumber,
    this.dateOfBirth,
    this.gender,
    this.address,
    this.locationSharingConsent = false,
    this.avatarUrl,
  });

  final String id;
  final String name;
  final String status;
  final String? memberId;
  final String? evocativeName;
  final String userType;
  final String? phoneNumber;
  final String? dateOfBirth;
  final String? gender;
  final String? address;
  final bool locationSharingConsent;
  final String? avatarUrl;
  String get displayName =>
      evocativeName?.isNotEmpty == true ? evocativeName! : name;

  Map<String, Object?> toJson() => {
    'userId': id,
    'fullName': name,
    'status': status,
    'circleMemberId': memberId,
    'evocativeName': evocativeName,
    'userType': userType,
    'locationSharingConsent': locationSharingConsent,
    'avatarUrl': avatarUrl,
  };

  factory CirclePerson.fromJson(Map<String, dynamic> json) => CirclePerson(
    id: _circleString(json['userId'] ?? json['memberUserId']),
    name: (json['fullName'] ?? '').toString(),
    status: (json['status'] ?? '').toString(),
    memberId: json['circleMemberId']?.toString(),
    evocativeName: json['evocativeName']?.toString(),
    userType: (json['userType'] ?? '').toString(),
    phoneNumber: json['phoneNumber']?.toString(),
    dateOfBirth: json['dateOfBirth']?.toString(),
    gender: json['gender']?.toString(),
    address: json['address']?.toString(),
    locationSharingConsent: json['locationSharingConsent'] == true,
    avatarUrl: json['avatarUrl']?.toString(),
  );
}

class SafetyCircleMemberPreview {
  const SafetyCircleMemberPreview({
    required this.code,
    required this.fullName,
    this.avatarUrl,
  });
  final String code;
  final String fullName;
  final String? avatarUrl;

  factory SafetyCircleMemberPreview.fromJson(Map<String, dynamic> json) =>
      SafetyCircleMemberPreview(
        code: json['connectionCode'].toString(),
        fullName: json['fullName'].toString(),
        avatarUrl: json['avatarUrl']?.toString(),
      );
}

class SafetyCircleJoinPreview {
  const SafetyCircleJoinPreview({
    required this.code,
    required this.circleName,
    required this.ownerName,
  });

  final String code;
  final String circleName;
  final String ownerName;

  factory SafetyCircleJoinPreview.fromJson(Map<String, dynamic> json) =>
      SafetyCircleJoinPreview(
        code: _circleString(json['connectionCode']),
        circleName: _circleString(json['circleName']),
        ownerName: _circleString(json['ownerName']),
      );
}

class OwnSafetyCircle {
  const OwnSafetyCircle({
    required this.id,
    required this.name,
    required this.owner,
    required this.connectionCode,
    required this.members,
  });

  final String id;
  final String name;
  final CirclePerson owner;
  final String connectionCode;
  final List<CirclePerson> members;

  Map<String, Object?> toJson() => {
    'circleId': id,
    'circleName': name,
    'owner': {...owner.toJson(), 'connectionCode': connectionCode},
    'members': members.map((item) => item.toJson()).toList(),
  };

  factory OwnSafetyCircle.fromJson(Map<String, dynamic> json) {
    final owner = Map<String, dynamic>.from(json['owner'] as Map);
    return OwnSafetyCircle(
      id: _circleString(json['circleId']),
      name: _circleString(json['circleName']),
      owner: CirclePerson.fromJson(owner),
      connectionCode: (owner['connectionCode'] ?? '').toString(),
      members: _circlePeople(json['members']),
    );
  }
}

class SafetyCircleMembership {
  const SafetyCircleMembership({
    required this.id,
    required this.name,
    required this.ownerName,
    this.ownerAvatarUrl,
    this.ownerUserType = '',
    this.ownerPhoneNumber,
    this.ownerDateOfBirth,
    this.ownerGender,
    this.ownerAddress,
    required this.status,
    required this.consent,
    required this.members,
  });

  final String id;
  final String name;
  final String ownerName;
  final String? ownerAvatarUrl;
  final String ownerUserType;
  final String? ownerPhoneNumber;
  final String? ownerDateOfBirth;
  final String? ownerGender;
  final String? ownerAddress;
  final String status;
  final bool consent;
  final List<CirclePerson> members;

  SafetyCircleMembership withConsent(bool value) => SafetyCircleMembership(
    id: id,
    name: name,
    ownerName: ownerName,
    ownerAvatarUrl: ownerAvatarUrl,
    ownerUserType: ownerUserType,
    ownerPhoneNumber: ownerPhoneNumber,
    ownerDateOfBirth: ownerDateOfBirth,
    ownerGender: ownerGender,
    ownerAddress: ownerAddress,
    status: status,
    consent: value,
    members: members,
  );

  Map<String, Object?> toJson() => {
    'circleId': id,
    'circleName': name,
    'ownerName': ownerName,
    'ownerAvatarUrl': ownerAvatarUrl,
    'ownerUserType': ownerUserType,
    'status': status,
    'locationSharingConsent': consent,
    'members': members.map((item) => item.toJson()).toList(),
  };

  factory SafetyCircleMembership.fromJson(Map<String, dynamic> json) =>
      SafetyCircleMembership(
        id: _circleString(json['circleId']),
        name: _circleString(json['circleName']),
        ownerName: _circleString(json['ownerName']),
        ownerAvatarUrl: json['ownerAvatarUrl']?.toString(),
        ownerUserType: (json['ownerUserType'] ?? '').toString(),
        ownerPhoneNumber: json['ownerPhoneNumber']?.toString(),
        ownerDateOfBirth: json['ownerDateOfBirth']?.toString(),
        ownerGender: json['ownerGender']?.toString(),
        ownerAddress: json['ownerAddress']?.toString(),
        status: _circleString(json['status']),
        consent: json['locationSharingConsent'] == true,
        members: _circlePeople(json['members']),
      );
}

class LiveLocationStatus {
  const LiveLocationStatus({
    required this.active,
    this.startedAt,
    this.expiresAt,
    this.lastCapturedAt,
  });

  final bool active;
  final DateTime? startedAt;
  final DateTime? expiresAt;
  final DateTime? lastCapturedAt;

  factory LiveLocationStatus.fromJson(Map<String, dynamic> json) =>
      LiveLocationStatus(
        active: json['active'] == true,
        startedAt: DateTime.tryParse((json['startedAt'] ?? '').toString()),
        expiresAt: DateTime.tryParse((json['expiresAt'] ?? '').toString()),
        lastCapturedAt: DateTime.tryParse(
          (json['lastCapturedAt'] ?? '').toString(),
        ),
      );
}

class CircleLiveLocation {
  const CircleLiveLocation({
    required this.circleId,
    required this.userId,
    required this.name,
    this.avatarUrl,
    required this.latitude,
    required this.longitude,
    this.accuracy,
    this.speed,
    this.device,
    required this.capturedAt,
    required this.freshUntil,
    this.expiresAt,
  });

  final String circleId;
  final String userId;
  final String name;
  final String? avatarUrl;
  final double latitude;
  final double longitude;
  final double? accuracy;
  final double? speed;
  final LiveDeviceStatus? device;
  final DateTime capturedAt;
  final DateTime freshUntil;
  final DateTime? expiresAt;

  String get key => '$circleId:$userId';

  factory CircleLiveLocation.fromJson(Map<String, dynamic> json) =>
      CircleLiveLocation(
        circleId: json['circleId'].toString(),
        userId: json['userId'].toString(),
        name: (json['displayName'] ?? '').toString(),
        avatarUrl: json['avatarUrl']?.toString(),
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
        accuracy: (json['accuracy'] as num?)?.toDouble(),
        speed: _validSpeed(json['speed']),
        device: json['device'] is Map
            ? LiveDeviceStatus.fromJson(
                Map<String, dynamic>.from(json['device'] as Map),
              )
            : null,
        capturedAt: DateTime.parse(json['capturedAt'].toString()),
        freshUntil: DateTime.parse(json['freshUntil'].toString()),
        expiresAt: DateTime.tryParse((json['expiresAt'] ?? '').toString()),
      );
}

class SafetyCircleSnapshot {
  const SafetyCircleSnapshot(this.own, this.memberships, this.fetchedAt);
  final OwnSafetyCircle own;
  final List<SafetyCircleMembership> memberships;
  final DateTime fetchedAt;
}

double? _validSpeed(Object? value) {
  final speed = (value as num?)?.toDouble();
  return speed != null && speed.isFinite && speed >= 0 ? speed : null;
}
