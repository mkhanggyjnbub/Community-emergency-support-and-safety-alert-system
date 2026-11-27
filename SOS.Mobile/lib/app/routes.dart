import '../presentation/screens/profile/supporter_registration_screen.dart';
import 'package:material_ui/material_ui.dart';

import '../presentation/screens/auth/change_password_screen.dart';
import '../presentation/screens/ekyc/ekyc_screen.dart';
import '../presentation/screens/auth/forgot_password_screen.dart';
import '../presentation/screens/auth/login_screen.dart';
import '../presentation/screens/auth/register_screen.dart';
import '../presentation/screens/credibility/credibility_screen.dart';
import '../presentation/screens/credibility/supporter_performance_screen.dart';
import '../presentation/screens/contact/contact_settings_screen.dart';
import '../presentation/screens/map/map_screen.dart';
import '../presentation/screens/notification/notification_screen.dart';
import '../presentation/screens/evidence/evidence_access_screen.dart';
import '../presentation/screens/settings/settings_screen.dart';
import '../presentation/screens/settings/edit_profile_screen.dart';
import '../presentation/screens/settings/iot_devices_screen.dart';
import '../presentation/screens/rescue/rescue_screen.dart';
import '../presentation/screens/rescue/rescue_request_details_screen.dart';
import '../models/location_model.dart';
import '../models/rescue_model.dart';
import '../presentation/screens/safety_circle/safety_circle_screen.dart';
import '../presentation/screens/safety_circle/safety_circle_join_screen.dart';
import '../presentation/screens/sos/sos_detail_screen.dart';
import '../presentation/screens/sos/sos_countdown_timer_screen.dart';
import '../presentation/screens/sos/sos_history_screen.dart';
import '../presentation/screens/sos/sos_screen.dart';
import '../presentation/screens/sos/sos_settings_screen.dart';
import '../presentation/screens/sos/sos_tracking_screen.dart';

abstract final class AppRoutes {
  static const home = '/';
  static const login = '/login';
  static const register = '/register';
  static const forgotPassword = '/forgot-password';
  static const sos = '/sos';
  static const sosDetail = '/sos/detail';
  static const sosCountdown = '/sos/countdown';
  static const sosHistory = '/sos/history';
  static const sosTracking = '/sos/tracking';
  static const sosSettings = '/sos/settings';
  static const rescue = '/rescue';
  static const rescueRequestDetails = '/rescue/request-details';
  static const safetyCircle = '/safety-circle';
  static const safetyCircleJoin = '/safety-circle/join';
  static const contacts = '/contacts';
  static const credibility = '/credibility';
  static const supporterPerformance = '/supporter-performance';
  static const contactSettings = '/settings/contacts';
  static const settings = '/settings';
  static const iotDevices = '/settings/iot-devices';
  static const map = '/map';
  static const notifications = '/notifications';
  static const evidenceAccess = '/evidence/access-requests';
  static const profile = '/profile';
  static const changePassword = '/change-password';
  static const editProfile = '/edit-profile';
  static const supporterRegistration = '/supporter-registration';
  static const ekyc = '/identity-verification';

  static final Map<String, WidgetBuilder> routes = {
    login: (_) => const LoginScreen(),
    register: (_) => const RegisterScreen(),
    forgotPassword: (_) => const ForgotPasswordScreen(),
    sos: (_) => const SosScreen(),
    sosDetail: (_) => const SosDetailScreen(),
    sosCountdown: (_) => const SosCountdownTimerScreen(),
    sosHistory: (_) => const SosHistoryScreen(),
    sosTracking: (_) => const SosTrackingScreen(),
    sosSettings: (_) => const SosSettingsScreen(),
    rescue: (_) => const RescueScreen(),
    rescueRequestDetails: (context) {
      final detail = ModalRoute.of(context)?.settings.arguments;
      return RescueRequestDetailsScreen(
        detail: detail is RescueDetail ? detail : null,
      );
    },
    safetyCircle: (_) => const SafetyCircleScreen(),
    safetyCircleJoin: (context) => SafetyCircleJoinScreen(
      scanOnOpen: ModalRoute.of(context)?.settings.arguments == true,
    ),
    contactSettings: (_) => const ContactSettingsScreen(),
    contacts: (_) => const ContactSettingsScreen(),
    credibility: (_) => const CredibilityScreen(),
    supporterPerformance: (_) => const SupporterPerformanceScreen(),
    map: (context) {
      final destination = ModalRoute.of(context)?.settings.arguments;
      return MapScreen(
        initialDirectionsDestination: destination is LocationDetail
            ? destination
            : null,
      );
    },
    notifications: (_) => const NotificationScreen(),
    evidenceAccess: (_) => const EvidenceAccessScreen(),
    profile: (_) => const SettingsScreen(),
    settings: (_) => const SettingsScreen(),
    iotDevices: (_) => const IotDevicesScreen(),
    changePassword: (_) => const ChangePasswordScreen(),
    editProfile: (_) => const EditProfileScreen(),
    ekyc: (_) => const EkycScreen(),
    supporterRegistration: (_) => const SupporterRegistrationScreen(),
  };
}
