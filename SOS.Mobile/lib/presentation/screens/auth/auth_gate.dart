import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../../data/repositories/auth_repository.dart';
import '../../../providers/connectivity_provider.dart';
import '../../../providers/session_provider.dart';
import '../home/home_screen.dart';
import 'login_screen.dart';

class AuthGate extends StatefulWidget {
  const AuthGate({super.key, this.requireAuthentication = true});

  final bool requireAuthentication;

  @override
  State<AuthGate> createState() => _AuthGateState();
}

class _AuthGateState extends State<AuthGate> {
  @override
  void initState() {
    super.initState();
    if (widget.requireAuthentication) {
      WidgetsBinding.instance.addPostFrameCallback((_) async {
        final connectivityProvider = context.read<ConnectivityProvider>();
        final sessionProvider = context.read<SessionProvider>();
        final authRepo = context.read<AuthRepository>();
        
        await sessionProvider.initialize();
        
        if (sessionProvider.state == SessionState.unauthenticated) {
          // If offline, bypass login screen
          if (connectivityProvider.isOffline) {
            if (mounted) {
              Navigator.of(context).pushReplacement(
                MaterialPageRoute(builder: (_) => const HomeScreen()),
              );
            }
            return;
          }
          
          // Try to refresh token
          await sessionProvider.attemptRefresh(authRepo);
        }
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!widget.requireAuthentication) return const HomeScreen();
    return Consumer<SessionProvider>(
      builder: (_, session, _) => switch (session.state) {
        SessionState.initializing => const Scaffold(
          body: Center(child: CircularProgressIndicator()),
        ),
        SessionState.authenticated => const HomeScreen(),
        SessionState.unauthenticated => const LoginScreen(),
      },
    );
  }
}
