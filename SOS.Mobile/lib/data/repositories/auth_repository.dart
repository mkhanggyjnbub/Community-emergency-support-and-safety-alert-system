abstract interface class AuthRepository {
  Future<void> login(String email, String password);
  Future<void> requestPasswordReset(String email);
}
