import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../config/api_config.dart';
import '../data/remote/api_client.dart';
import '../data/remote/auth_api.dart';
import '../data/remote/notification_api.dart';
import '../data/repositories/auth_repository.dart';
import '../data/repositories/notification_repository.dart';
import '../data/repositories/session_repository.dart';
import '../presentation/screens/auth/staff_login_screen.dart';
import '../presentation/screens/notifications/staff_inbox_screen.dart';
import '../providers/auth_provider.dart';
import '../providers/notification_provider.dart';
import '../providers/session_provider.dart';
import '../services/google_sign_in_service.dart';
import '../services/notification_service.dart';
import '../services/signalr_service.dart';

class StaffApp extends StatefulWidget {
  const StaffApp({super.key});

  @override
  State<StaffApp> createState() => _StaffAppState();
}

class _StaffAppState extends State<StaffApp> with WidgetsBindingObserver {
  final _client = ApiClient();
  final _notificationService = NotificationService();
  late final SessionProvider _session;
  late final AuthProvider _auth;
  late final NotificationProvider _notifications;

  @override
  void initState() {
    super.initState();
    final sessions = SessionRepository();
    final auth = AuthRepository(AuthApi(_client));
    _session = SessionProvider(sessions, auth);
    _auth = AuthProvider(auth, sessions, _session, GoogleSignInService());
    _notifications = NotificationProvider(
      NotificationRepository(NotificationApi(_client)),
      _session,
      _notificationService,
      SignalRService(ApiConfig.signalRHubUrl(ApiConfig.baseUrl)),
    );
    WidgetsBinding.instance.addObserver(this);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) unawaited(_start());
    });
  }

  Future<void> _start() async {
    await _notificationService.requestPermissionOnce();
    if (mounted) await _session.restore();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _notifications.onResume();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _notifications.dispose();
    _auth.dispose();
    _session.dispose();
    _client.close();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    const primary = Color(0xFF117A40);

    return MultiProvider(
      providers: [
        ChangeNotifierProvider.value(value: _session),
        ChangeNotifierProvider.value(value: _auth),
        ChangeNotifierProvider.value(value: _notifications),
      ],
      child: MaterialApp(
        title: 'Community SOS Staff',
        debugShowCheckedModeBanner: false,
        theme: ThemeData(
          colorScheme: ColorScheme.fromSeed(
            seedColor: primary,
          ).copyWith(primary: primary),
          fontFamily: 'Be Vietnam Pro',
          scaffoldBackgroundColor: const Color(0xFFF5F7ED),
        ),
        home: const _StaffHome(),
      ),
    );
  }
}

class _StaffHome extends StatelessWidget {
  const _StaffHome();

  @override
  Widget build(BuildContext context) {
    final session = context.watch<SessionProvider>();
    if (session.restoring) {
      return const Scaffold(body: Center(child: CircularProgressIndicator()));
    }
    if (session.session != null) return const StaffInboxScreen();
    final auth = context.watch<AuthProvider>();
    return StaffLoginScreen(
      signIn: auth.signIn,
      signInWithGoogle: auth.signInWithGoogle,
      signingIn: auth.signingIn,
      error: auth.error,
      googleFeedback: auth.googleFeedback,
    );
  }
}
