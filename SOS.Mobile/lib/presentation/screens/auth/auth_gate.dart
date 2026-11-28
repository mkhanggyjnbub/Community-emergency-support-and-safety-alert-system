import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../providers/auth_provider.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../components/main_tabs.dart';
import 'login_screen.dart';
import '../home/home_screen.dart';

class AuthGate extends StatefulWidget {
  const AuthGate({super.key, this.requireAuthentication = true});

  final bool requireAuthentication;

  @override
  State<AuthGate> createState() => _AuthGateState();
}

class _AuthGateState extends State<AuthGate> {
  String? _sosOwnerUserId;
  ConnectivityProvider? _connectivityProvider;
  bool _recoveringSession = false;
  bool _guestMode = false;

  @override
  void initState() {
    super.initState();
    if (widget.requireAuthentication) {
      WidgetsBinding.instance.addPostFrameCallback((_) => _checkSession());
    }
  }

  Future<void> _checkSession() async {
    final connectivityProvider = context.read<ConnectivityProvider>();
    final sessionProvider = context.read<SessionProvider>();
    _connectivityProvider ??= connectivityProvider
      ..addListener(_handleConnectivityChange);

    await connectivityProvider.initialize();
    await sessionProvider.initialize();
    if (!mounted) return;
    await _recoverSessionForConnectivity();
  }

  void _handleConnectivityChange() {
    unawaited(_recoverSessionForConnectivity());
  }

  Future<void> _recoverSessionForConnectivity() async {
    if (!mounted || _recoveringSession) return;
    final connectivityProvider = context.read<ConnectivityProvider>();
    final sessionProvider = context.read<SessionProvider>();
    if (!connectivityProvider.isOnline) {
      await sessionProvider.useOfflineSession();
      return;
    }
    final canRecover =
        sessionProvider.state == SessionState.unauthenticated ||
        sessionProvider.state == SessionState.authenticatedOffline;
    if (!canRecover) return;

    _recoveringSession = true;
    try {
      try {
        await sessionProvider.validateOnlineSession(
          context.read<AuthProvider>().repository,
        );
      } catch (_) {
        // Connectivity does not guarantee that the API is reachable. Keep a
        // verified local session available until refresh can be retried.
        await sessionProvider.useOfflineSession();
      }
    } finally {
      if (mounted && !context.read<ConnectivityProvider>().isOnline) {
        await sessionProvider.useOfflineSession();
      }
      if (mounted) setState(() => _recoveringSession = false);
    }
  }

  @override
  void dispose() {
    _connectivityProvider?.removeListener(_handleConnectivityChange);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (!widget.requireAuthentication) return const MainTabs();
    return Consumer<SessionProvider>(
      builder: (_, session, _) {
        if (session.hasAuthenticatedSession) _guestMode = false;
        _synchronizeSosSession(session);
        return switch (session.state) {
          SessionState.initializing => const Scaffold(
            body: Center(child: CircularProgressIndicator()),
          ),
          SessionState.authenticated => MainTabs(
            key: ValueKey(session.currentUser?.id),
          ),
          SessionState.authenticatedOffline => Scaffold(
            body: SafeArea(
              child: Column(
                children: [
                  MaterialBanner(
                    content: const Text(
                      'Offline session. Showing saved data; online features are unavailable.',
                    ),
                    actions: [
                      TextButton(
                        onPressed: _recoveringSession
                            ? null
                            : _recoverSessionForConnectivity,
                        child: const Text('Retry connection'),
                      ),
                    ],
                  ),
                  Expanded(
                    child: MainTabs(key: ValueKey(session.currentUser?.id)),
                  ),
                ],
              ),
            ),
          ),
          SessionState.unauthenticated =>
            _guestMode
                ? HomeScreen(
                    guestMode: true,
                    onSignIn: () => setState(() => _guestMode = false),
                  )
                : LoginScreen(
                    onContinueAsGuest: () => setState(() => _guestMode = true),
                  ),
          SessionState.error => Scaffold(
            body: Center(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(
                    session.errorMessage ?? 'Unable to restore your session.',
                  ),
                  const SizedBox(height: 12),
                  FilledButton(
                    onPressed: session.initialize,
                    child: const Text('Try again'),
                  ),
                ],
              ),
            ),
          ),
        };
      },
    );
  }

  void _synchronizeSosSession(SessionProvider session) {
    final ownerUserId = session.hasAuthenticatedSession
        ? session.currentUser?.id
        : null;
    if (_sosOwnerUserId == ownerUserId) return;
    _sosOwnerUserId = ownerUserId;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      final sosProvider = context.read<SosProvider>();
      if (ownerUserId == null) {
        sosProvider.clearSession();
      } else {
        sosProvider.initialize();
      }
    });
  }
}
