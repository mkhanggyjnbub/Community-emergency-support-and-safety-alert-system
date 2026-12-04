import '../../models/app_failure.dart';
import '../../services/google_sign_in_service.dart' as shared;
import '../models/staff_api_error.dart';

class GoogleSignInService {
  GoogleSignInService({shared.GoogleSignInService? google})
    : _google = google ?? shared.GoogleSignInService();

  final shared.GoogleSignInService _google;

  Future<String?> authenticate() async {
    try {
      // Share OAuth configuration and SDK initialization with the User app.
      return await _google.authenticate();
    } on AppFailure catch (failure) {
      throw StaffApiError(failure.message);
    }
  }
}
