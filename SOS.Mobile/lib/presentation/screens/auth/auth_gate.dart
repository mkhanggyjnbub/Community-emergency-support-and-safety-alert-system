import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

<<<<<<< HEAD
=======
import '../../../data/repositories/auth_repository.dart';
import '../../../providers/auth_provider.dart';
import '../../../providers/connectivity_provider.dart';
>>>>>>> origin/develop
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
<<<<<<< HEAD
      WidgetsBinding.instance.addPostFrameCallback((_) {
        context.read<SessionProvider>().initialize();
      });
=======
      _checkSession();
    }
  }

  Future<void> _checkSession() async {
    final connectivityProvider = context.read<ConnectivityProvider>();
    final sessionProvider = context.read<SessionProvider>();
    final authRepo = context.read<AuthProvider>().repository;

    // Ensure connectivity is checked first
    await connectivityProvider.initialize();
    await sessionProvider.initialize();

    if (sessionProvider.state == SessionState.unauthenticated) {
      // If offline, bypass login screen
      if (!connectivityProvider.isOnline) {
        if (mounted) {
          Navigator.of(context).pushReplacement(
            MaterialPageRoute(builder: (_) => const HomeScreen()),
          );
        }
        return;
      }

      // Try to refresh token if online
      final refreshed = await sessionProvider.attemptRefresh(authRepo);
      if (!refreshed && mounted) {
        // Stay on AuthGate, Consumer will show LoginScreen
      }
>>>>>>> origin/develop
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!widget.requireAuthentication) return const HomeScreen();
    return Consumer<SessionProvider>(
<<<<<<< HEAD
      builder: (context, session, _) => switch (session.state) {
=======
      builder: (_, session, _) => switch (session.state) {
>>>>>>> origin/develop
        SessionState.initializing => const Scaffold(
          body: Center(child: CircularProgressIndicator()),
        ),
        SessionState.authenticated => const HomeScreen(),
        SessionState.unauthenticated => const LoginScreen(),
<<<<<<< HEAD
        SessionState.error => Scaffold(
          body: Center(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(session.errorMessage ?? 'Unable to restore your session.'),
                const SizedBox(height: 12),
                FilledButton(
                  onPressed: session.initialize,
                  child: const Text('Try again'),
                ),
              ],
            ),
          ),
        ),
=======
>>>>>>> origin/develop
      },
    );
  }
}
