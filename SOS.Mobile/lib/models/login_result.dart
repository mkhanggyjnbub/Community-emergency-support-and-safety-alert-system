import 'user_model.dart';

class LoginResult {
  const LoginResult({required this.accessToken, required this.user});

  final String accessToken;
  final UserModel user;
}
