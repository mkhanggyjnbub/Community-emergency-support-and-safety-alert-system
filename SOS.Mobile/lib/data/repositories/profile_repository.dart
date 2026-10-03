import '../../models/user_model.dart';
import '../remote/profile_api.dart';

abstract interface class ProfileRepository {
  Future<UserModel> getProfile();
}

class RemoteProfileRepository implements ProfileRepository {
  const RemoteProfileRepository(this._api);

  final ProfileApi _api;

  @override
  Future<UserModel> getProfile() async {
    final response = await _api.getProfile();

    if (response is Map<String, dynamic> && response['success'] == true) {
      final data = response['data'] as Map<String, dynamic>;
      return UserModel(
        id: data['id'] as String,
        fullName: data['fullName'] as String? ?? 'SOS User',
        email: data['email'] as String,
        phoneNumber: data['phoneNumber'] as String?,
        avatarUrl: data['avatarUrl'] as String?,
        userType: 'Customer', // Derived from token normally, or fallback
        credibilityScore: data['credibilityScore'] as int? ?? 0,
        connectionCode: data['connectionCode'] as String?,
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
}
