import 'dart:io';
import '../../models/app_failure.dart';
import '../../models/user_model.dart';
import '../../models/sos_user_profile.dart';
import '../remote/profile_api.dart';

abstract final class ProfileCachePolicy {
  static bool isFresh(DateTime? fetchedAt) =>
      fetchedAt != null &&
      DateTime.now().difference(fetchedAt) < const Duration(minutes: 5);
}

abstract interface class ProfileRepository {
  Future<SosUserProfile> getSosUser(String sosId, String? notificationId);
  Future<UserModel> getProfile();
  Future<UserModel> updateProfile(
    Map<String, String> data, {
    String? avatarPath,
  });
  Future<UserModel> updateSupportAvailability(bool isAvailable);
}

class RemoteProfileRepository implements ProfileRepository {
  const RemoteProfileRepository(this._api);

  final ProfileApi _api;
  @override
  Future<SosUserProfile> getSosUser(
    String sosId,
    String? notificationId,
  ) async {
    final response = await _api.getSosUser(sosId, notificationId);
    if (response is! Map<String, dynamic> ||
        response['success'] != true ||
        response['data'] is! Map<String, dynamic>) {
      throw const AppFailure(
        FailureKind.server,
        'Could not load user profile.',
      );
    }
    return SosUserProfile.fromJson(response['data'] as Map<String, dynamic>);
  }

  @override
  Future<UserModel> getProfile() async {
    final response = await _api.getProfile();

    if (response is Map<String, dynamic> && response['success'] == true) {
      final data = response['data'] as Map<String, dynamic>;
      final userRole =
          data['role'] as String? ?? data['userType'] as String? ?? 'Customer';
      return UserModel(
        id: data['id'] as String,
        fullName: data['fullName'] as String? ?? 'SOS User',
        email: data['email'] as String,
        phoneNumber: data['phoneNumber'] as String?,
        avatarUrl: data['avatarUrl'] as String?,
        userType: userRole,
        credibilityScore: data['credibilityScore'] as int? ?? 0,
        supportPoints: data['supportPoints'] as int?,
        connectionCode: data['connectionCode'] as String?,
        gender: data['gender'] as String?,
        dateOfBirth: data['dateOfBirth'] as String?,
        address: data['address'] as String?,
        supporterStatus: data['supporterStatus'] as String?,
        isAvailableForSupport: data['isAvailableForSupport'] == true,
        createdAt: data['createdAt'] != null
            ? DateTime.tryParse(data['createdAt'] as String)
            : null,
      );
    }

    throw Exception(
      response is Map<String, dynamic>
          ? response['message']
          : 'Failed to fetch profile',
    );
  }

  @override
  Future<UserModel> updateProfile(
    Map<String, String> data, {
    String? avatarPath,
  }) async {
    if (avatarPath != null) {
      if (!RegExp(
        r'\.(jpe?g|png)$',
        caseSensitive: false,
      ).hasMatch(avatarPath)) {
        throw const AppFailure(
          FailureKind.validation,
          'Avatar must be JPG, JPEG or PNG.',
        );
      }
      final size = await File(avatarPath).length();
      if (size == 0 || size > 5 * 1024 * 1024) {
        throw const AppFailure(
          FailureKind.validation,
          'Avatar must be no larger than 5 MB and cannot be empty.',
        );
      }
    }
    final response = await _api.updateProfile(data, avatarPath: avatarPath);
    if (response is Map<String, dynamic> && response['success'] == true) {
      final resData = response['data'] as Map<String, dynamic>;
      final userRole =
          resData['role'] as String? ??
          resData['userType'] as String? ??
          'Customer';
      return UserModel(
        id: resData['id'] as String,
        fullName: resData['fullName'] as String? ?? 'SOS User',
        email: resData['email'] as String,
        phoneNumber: resData['phoneNumber'] as String?,
        avatarUrl: resData['avatarUrl'] as String?,
        userType: userRole,
        credibilityScore: resData['credibilityScore'] as int? ?? 0,
        supportPoints: resData['supportPoints'] as int?,
        connectionCode: resData['connectionCode'] as String?,
        gender: resData['gender'] as String?,
        dateOfBirth: resData['dateOfBirth'] as String?,
        address: resData['address'] as String?,
        supporterStatus: resData['supporterStatus'] as String?,
        isAvailableForSupport: resData['isAvailableForSupport'] == true,
        createdAt: resData['createdAt'] != null
            ? DateTime.tryParse(resData['createdAt'] as String)
            : null,
      );
    }
    throw Exception(
      response is Map<String, dynamic>
          ? response['message']
          : 'Failed to update profile',
    );
  }

  @override
  Future<UserModel> updateSupportAvailability(bool isAvailable) async {
    final response = await _api.updateSupportAvailability(isAvailable);
    if (response is Map<String, dynamic> &&
        response['success'] == true &&
        response['data'] is Map<String, dynamic>) {
      final data = response['data'] as Map<String, dynamic>;
      return UserModel(
        id: data['id'] as String,
        fullName: data['fullName'] as String? ?? 'SOS User',
        email: data['email'] as String,
        phoneNumber: data['phoneNumber'] as String?,
        avatarUrl: data['avatarUrl'] as String?,
        userType: data['role'] as String? ?? 'Supporter',
        credibilityScore: data['credibilityScore'] as int? ?? 0,
        supportPoints: data['supportPoints'] as int?,
        connectionCode: data['connectionCode'] as String?,
        gender: data['gender'] as String?,
        dateOfBirth: data['dateOfBirth'] as String?,
        address: data['address'] as String?,
        supporterStatus: data['supporterStatus'] as String?,
        isAvailableForSupport: data['isAvailableForSupport'] == true,
        createdAt: data['createdAt'] != null
            ? DateTime.tryParse(data['createdAt'] as String)
            : null,
      );
    }
    throw const AppFailure(
      FailureKind.server,
      'Unable to update support availability.',
    );
  }
}
