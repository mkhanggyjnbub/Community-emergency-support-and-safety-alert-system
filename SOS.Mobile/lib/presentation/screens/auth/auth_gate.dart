import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../providers/auth_provider.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../components/main_tabs.dart';
import 'login_screen.dart';

class AuthGate extends StatefulWidget {
  const AuthGate({super.key, this.requireAuthentication = true});

  final bool requireAuthentication;

  @override
  State<AuthGate> createState() => _AuthGateState();
}

class _AuthGateState extends State<AuthGate> {
  String? _sosOwnerUserId;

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
    final authRepo = context.read<AuthProvider>().repository;

    await connectivityProvider.initialize();
    await sessionProvider.initialize();

    if (sessionProvider.state == SessionState.unauthenticated &&
        connectivityProvider.isOnline) {
      await sessionProvider.attemptRefresh(authRepo);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!widget.requireAuthentication) return const MainTabs();
    return Consumer<SessionProvider>(
      builder: (_, session, _) {
        _synchronizeSosSession(session);
        return switch (session.state) {
          SessionState.initializing => const Scaffold(
            body: Center(child: CircularProgressIndicator()),
          ),
          SessionState.authenticated => MainTabs(
            key: ValueKey(session.currentUser?.id),
          ),
          SessionState.unauthenticated => const LoginScreen(),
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
    final ownerUserId = session.state == SessionState.authenticated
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
