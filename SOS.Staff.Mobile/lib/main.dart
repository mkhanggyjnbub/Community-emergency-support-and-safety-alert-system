import 'dart:async';

import 'package:material_ui/material_ui.dart';

import 'staff_inbox_screen.dart';
import 'staff_login_screen.dart';
import 'staff_workspace.dart';

void main() => runApp(const StaffApp());

class StaffApp extends StatefulWidget {
  const StaffApp({super.key});

  @override
  State<StaffApp> createState() => _StaffAppState();
}

class _StaffAppState extends State<StaffApp> with WidgetsBindingObserver {
  final _workspace = StaffWorkspace();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    unawaited(_workspace.restore());
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _workspace.onResume();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _workspace.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    const primary = Color(0xFF117A40);

    return MaterialApp(
      title: 'Community SOS Staff',
      debugShowCheckedModeBanner: false,
      theme: ThemeData(
        colorScheme: ColorScheme.fromSeed(seedColor: primary)
            .copyWith(primary: primary),
        fontFamily: 'Be Vietnam Pro',
        scaffoldBackgroundColor: const Color(0xFFF5F7ED),
      ),
      home: ListenableBuilder(
        listenable: _workspace,
        builder: (context, _) {
          if (_workspace.restoring) {
            return const Scaffold(
              body: Center(child: CircularProgressIndicator()),
            );
          }
          if (_workspace.session != null) {
            return StaffInboxScreen(workspace: _workspace);
          }
          return StaffLoginScreen(
            signIn: _workspace.signIn,
            signInWithGoogle: _workspace.signInWithGoogle,
            signingIn: _workspace.signingIn,
            error: _workspace.loginError,
          );
        },
      ),
    );
  }
}
