import 'staff_api_error.dart';

class StaffSession {
  const StaffSession({
    required this.id,
    required this.name,
    required this.role,
    required this.accessToken,
    required this.refreshToken,
  });

  factory StaffSession.fromJson(Map<String, dynamic> json) {
    if (json['loginType'] != 'STAFF') {
      throw const StaffApiError('Sign in with a staff account.');
    }
    return StaffSession(
      id: json['userId'] as String,
      name: json['fullName'] as String,
      role: json['role'] as String,
      accessToken: json['token'] as String,
      refreshToken: json['refreshToken'] as String,
    );
  }

  final String id;
  final String name;
  final String role;
  final String accessToken;
  final String refreshToken;

  Map<String, String> toJson() => {
    'loginType': 'STAFF',
    'userId': id,
    'fullName': name,
    'role': role,
    'token': accessToken,
    'refreshToken': refreshToken,
  };
}
