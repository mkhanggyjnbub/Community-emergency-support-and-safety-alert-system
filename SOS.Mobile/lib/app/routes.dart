import 'package:flutter/material.dart';

import '../presentation/screens/auth/forgot_password_screen.dart';
import '../presentation/screens/auth/login_screen.dart';
import '../presentation/screens/auth/register_screen.dart';
import '../presentation/screens/contact/contact_screen.dart';
import '../presentation/screens/credibility/credibility_screen.dart';
import '../presentation/screens/home/home_screen.dart';
import '../presentation/screens/map/map_screen.dart';
import '../presentation/screens/notification/notification_screen.dart';
import '../presentation/screens/profile/profile_screen.dart';
import '../presentation/screens/rescue/rescue_screen.dart';
import '../presentation/screens/safety_circle/safety_circle_screen.dart';
import '../presentation/screens/sos/sos_detail_screen.dart';
import '../presentation/screens/sos/sos_history_screen.dart';
import '../presentation/screens/sos/sos_screen.dart';
import '../presentation/screens/sos/sos_settings_screen.dart';

abstract final class AppRoutes {
  static const home = '/';
  static const login = '/login';
  static const register = '/register';
  static const forgotPassword = '/forgot-password';
  static const sos = '/sos';
  static const sosDetail = '/sos/detail';
  static const sosHistory = '/sos/history';
  static const sosSettings = '/sos/settings';
  static const rescue = '/rescue';
  static const safetyCircle = '/safety-circle';
  static const contacts = '/contacts';
  static const credibility = '/credibility';
  static const map = '/map';
  static const notifications = '/notifications';
  static const profile = '/profile';

  static Map<String, WidgetBuilder> get routes => {
    home: (_) => const HomeScreen(),
    login: (_) => const LoginScreen(),
    register: (_) => const RegisterScreen(),
    forgotPassword: (_) => const ForgotPasswordScreen(),
    sos: (_) => const SosScreen(),
    sosDetail: (_) => const SosDetailScreen(),
    sosHistory: (_) => const SosHistoryScreen(),
    sosSettings: (_) => const SosSettingsScreen(),
    rescue: (_) => const RescueScreen(),
    safetyCircle: (_) => const SafetyCircleScreen(),
    contacts: (_) => const ContactScreen(),
    credibility: (_) => const CredibilityScreen(),
    map: (_) => const MapScreen(),
    notifications: (_) => const NotificationScreen(),
    profile: (_) => const ProfileScreen(),
  };
}
