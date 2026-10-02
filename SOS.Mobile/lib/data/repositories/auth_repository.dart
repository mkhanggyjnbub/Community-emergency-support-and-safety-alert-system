import '../../models/login_result.dart';

abstract interface class AuthRepository {
  Future<LoginResult> login(String email, String password);
}
