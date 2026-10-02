import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../models/app_failure.dart';
import 'session_provider.dart';

enum AuthSubmissionState { idle, submitting, error }

class AuthProvider extends ChangeNotifier {
  AuthProvider(this._repository, this._sessionProvider);

  final AuthRepository _repository;
  final SessionProvider _sessionProvider;

  AuthSubmissionState state = AuthSubmissionState.idle;
  String? errorMessage;

  bool get isSubmitting => state == AuthSubmissionState.submitting;

  Future<bool> login(String email, String password) async {
    if (isSubmitting) return false;
    state = AuthSubmissionState.submitting;
    errorMessage = null;
    notifyListeners();

    try {
      final result = await _repository.login(email, password);
      await _sessionProvider.establishSession(result.user, result.accessToken);
      state = AuthSubmissionState.idle;
      notifyListeners();
      return true;
    } on AppFailure catch (error) {
      state = AuthSubmissionState.error;
      errorMessage = error.message;
      notifyListeners();
      return false;
    } catch (_) {
      state = AuthSubmissionState.error;
      errorMessage = 'Đăng nhập không thành công. Vui lòng thử lại.';
      notifyListeners();
      return false;
    }
  }
}
