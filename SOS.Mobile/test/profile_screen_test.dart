import 'package:community_emergency_sos/app/routes.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/profile/profile_screen.dart';
import 'package:community_emergency_sos/providers/profile_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

void main() {
  for (final (role, points) in [
    ('Customer', null),
    ('Supporter', 57),
    ('Customer', 35),
  ]) {
    testWidgets(
      '$role with support balance $points sees only applicable cards',
      (tester) async {
        final user = UserModel(
          id: 'owner',
          fullName: 'Emergency profile',
          email: 'owner@example.test',
          userType: role,
          credibilityScore: 72,
          supportPoints: points,
          contentTemplate: 'Use the north entrance',
        );
        final repository = _UnavailableProfileRepository();
        final session = SessionProvider(_UnusedSessionRepository())
          ..currentUser = user
          ..state = SessionState.authenticatedOffline;
        final profile = ProfileProvider(repository, session);
        addTearDown(profile.dispose);
        addTearDown(session.dispose);

        await tester.pumpWidget(_screen(profile, session));
        await tester.pumpAndSettle();

        expect(find.text(user.fullName), findsOneWidget);
        expect(find.text(user.contentTemplate), findsOneWidget);
        expect(find.text('72 / 100'), findsOneWidget);
        if (points == null) {
          expect(find.text('Trust score'), findsOneWidget);
          expect(find.text('Support points'), findsNothing);
        } else {
          expect(find.text('Support points'), findsOneWidget);
          expect(find.text('$points pts'), findsOneWidget);
        }
        await tester.tap(find.text('Setting SOS'));
        await tester.pumpAndSettle();
        expect(find.text('SOS settings destination'), findsOneWidget);
        expect(repository.reads, 0);
      },
    );
  }

  testWidgets('profile keeps the cached account visible when refresh fails', (
    tester,
  ) async {
    final repository = _UnavailableProfileRepository();
    final session = SessionProvider(_UnusedSessionRepository())
      ..currentUser = const UserModel(
        id: 'cached',
        fullName: 'Cached profile',
        email: 'cached@example.test',
      )
      ..state = SessionState.authenticated;
    final profile = ProfileProvider(repository, session);
    addTearDown(profile.dispose);
    addTearDown(session.dispose);

    await tester.pumpWidget(_screen(profile, session));
    await tester.pumpAndSettle();

    expect(repository.reads, 1);
    expect(find.text('Cached profile'), findsOneWidget);
    expect(find.text('Profile API unavailable'), findsOneWidget);
  });
}

Widget _screen(ProfileProvider profile, SessionProvider session) {
  return MultiProvider(
    providers: [
      ChangeNotifierProvider.value(value: session),
      ChangeNotifierProvider.value(value: profile),
      ChangeNotifierProvider(
        create: (_) => SosProvider(_UnusedSosRepository(), LocationService()),
      ),
    ],
    child: MaterialApp(
      routes: {
        AppRoutes.sosSettings: (_) =>
            const Scaffold(body: Text('SOS settings destination')),
      },
      home: const ProfileScreen(),
    ),
  );
}

class _UnavailableProfileRepository extends Fake implements ProfileRepository {
  int reads = 0;

  @override
  Future<UserModel> getProfile() async {
    reads++;
    throw const AppFailure(FailureKind.network, 'Profile API unavailable');
  }
}

class _UnusedSessionRepository extends Fake implements SessionRepository {}

class _UnusedSosRepository extends Fake implements SosRepository {}
