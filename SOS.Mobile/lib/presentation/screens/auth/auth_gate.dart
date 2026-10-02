import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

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
      WidgetsBinding.instance.addPostFrameCallback((_) {
        context.read<SessionProvider>().initialize();
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!widget.requireAuthentication) return const HomeScreen();
    return Consumer<SessionProvider>(
      builder: (context, session, _) => switch (session.state) {
        SessionState.initializing => const Scaffold(
          body: Center(child: CircularProgressIndicator()),
        ),
        SessionState.authenticated => const HomeScreen(),
        SessionState.unauthenticated => const LoginScreen(),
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
      },
    );
  }
}
