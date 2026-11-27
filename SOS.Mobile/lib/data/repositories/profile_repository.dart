import 'dart:io';
import 'dart:async';
import 'package:http/http.dart' as http;
import '../../models/app_failure.dart';
import '../../models/user_model.dart';
import '../../models/sos_user_profile.dart';
import '../../models/province_address_option.dart';
import '../remote/profile_api.dart';

abstract final class ProfileCachePolicy {
  static bool isFresh(DateTime? fetchedAt) =>
      fetchedAt != null &&
      DateTime.now().difference(fetchedAt) < const Duration(minutes: 5);
}

abstract interface class ProfileRepository {
  Future<List<ProvinceAddressOption>> getAddressOptions();
  Future<SosUserProfile> getSosUser(String sosId, String? notificationId);
  Future<SosUserProfile> getMapCreator(String type, String id);
  Future<UserModel> getProfile();
  Future<UserModel> updateProfile(
    Map<String, String> data, {
    String? avatarPath,
  });
  Future<UserModel> updateSupportAvailability(bool isAvailable);
  Future<void> updateSupportLocation({
    required double latitude,
    required double longitude,
    required DateTime capturedAt,
  });
}

class RemoteProfileRepository implements ProfileRepository {
  const RemoteProfileRepository(this._api);

  final ProfileApi _api;
  @override
  Future<List<ProvinceAddressOption>> getAddressOptions() async {
    final response = await _request(() => _api.getAddressOptions());
    if (response is Map<String, dynamic> &&
        response['success'] == true &&
        response['data'] is List) {
      return (response['data'] as List)
          .map(
            (item) => ProvinceAddressOption.fromJson(
              Map<String, dynamic>.from(item as Map),
            ),
          )
          .toList();
    }
    throw const AppFailure(
      FailureKind.network,
      'Address options are unavailable. Please retry.',
    );
  }

  Future<Object?> _request(Future<Object?> Function() action) async {
    try {
      return await action();
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'The request timed out. Please try again.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the server. Please check your connection and try again.',
      );
    } on http.RequestAbortedException {
      rethrow;
    } on http.ClientException {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the server. Please check your connection and try again.',
      );
    }
  }

  @override
  Future<SosUserProfile> getSosUser(String sosId, String? notificationId) =>
      _getMiniProfile(() => _api.getSosUser(sosId, notificationId));

  @override
  Future<SosUserProfile> getMapCreator(String type, String id) =>
      _getMiniProfile(() => _api.getMapCreator(type, id));

  Future<SosUserProfile> _getMiniProfile(
    Future<Object?> Function() load,
  ) async {
    final response = await _request(load);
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
    final response = await _request(_api.getProfile);

    if (response is Map<String, dynamic> && response['success'] == true) {
      final data = response['data'] as Map<String, dynamic>;
      final userRole =
          data['role'] as String? ?? data['userType'] as String? ?? 'Customer';
      return UserModel(
        id: data['id'] as String,
        fullName: data['fullName'] as String? ?? 'SOS User',
        email: data['email'] as String,
        phoneNumber: data['phoneNumber'] as String?,
        isEkycVerified: data['isEkycVerified'] as bool?,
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
    final response = await _request(
      () => _api.updateProfile(data, avatarPath: avatarPath),
    );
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
        isEkycVerified: resData['isEkycVerified'] as bool?,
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
        isEkycVerified: data['isEkycVerified'] as bool?,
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

  @override
  Future<void> updateSupportLocation({
    required double latitude,
    required double longitude,
    required DateTime capturedAt,
  }) async {
    final response = await _request(
      () => _api.updateSupportLocation(
        latitude: latitude,
        longitude: longitude,
        capturedAt: capturedAt,
      ),
    );
    if (response is Map<String, dynamic> && response['success'] == true) return;
    throw const AppFailure(
      FailureKind.server,
      'Unable to update your support location.',
    );
  }
}
