import 'package:community_emergency_sos/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/password_status.dart';
import 'package:community_emergency_sos/providers/auth_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/presentation/screens/auth/change_password_screen.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  for (final hasPassword in [false, true]) {
    testWidgets(
      'password form has ${hasPassword ? 3 : 2} fields for status $hasPassword',
      (tester) async {
        final session = SessionProvider(_SessionRepository());
        final auth = AuthProvider(
          repository: _AuthRepository(hasPassword),
          sessionProvider: session,
        );
        addTearDown(auth.dispose);
        addTearDown(session.dispose);
        await tester.pumpWidget(
          ChangeNotifierProvider.value(
            value: auth,
            child: const MaterialApp(home: ChangePasswordScreen()),
          ),
        );
        await tester.pumpAndSettle();
        expect(find.byType(TextFormField), findsNWidgets(hasPassword ? 3 : 2));
        expect(
          find.text('Current Password'),
          hasPassword ? findsOneWidget : findsNothing,
        );
      },
    );
  }
}

class _AuthRepository implements AuthRepository {
  _AuthRepository(this.hasPassword);
  final bool hasPassword;
  @override
  Future<PasswordStatus> getPasswordStatus() async =>
      PasswordStatus(hasPassword: hasPassword, isGoogleLinked: true);
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class _SessionRepository implements SessionRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}
