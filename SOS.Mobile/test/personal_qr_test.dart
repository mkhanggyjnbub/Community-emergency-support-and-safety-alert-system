import 'dart:convert';

import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/components/notification_bell.dart';
import 'package:community_emergency_sos/presentation/components/personal_qr.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/profile_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:qr_flutter/qr_flutter.dart';

const user = UserModel(
  id: 'A',
  fullName: 'Nguyễn Văn An',
  email: 'private@example.test',
  connectionCode: 'CODE1234',
);
String token() =>
    'e30.${base64Url.encode(utf8.encode(jsonEncode({'sub': 'A', 'exp': DateTime.now().millisecondsSinceEpoch ~/ 1000 + 3600})))}.test';

class Profiles implements ProfileRepository {
  bool fail = false;
  @override
  Future<UserModel> getProfile() async {
    if (fail) throw Exception('Unable to load profile');
    return user;
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class Sessions implements SessionRepository, MutableSessionRepository {
  @override
  Future<void> establishSession(UserModel user, String token) async {}
  @override
  Future<void> writeCurrentUser(UserModel user) async {}
  @override
  Future<void> clearSession() async {}
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class Notifications implements NotificationRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

void main() {
  late SessionProvider session;
  late ProfileProvider profile;
  late NotificationProvider notifications;
  late Profiles repository;
  Future<void> mount(WidgetTester tester, {bool cached = true}) async {
    session = SessionProvider(Sessions());
    await session.establishSession(
      cached
          ? user
          : const UserModel(
              id: 'A',
              fullName: 'Nguyễn Văn An',
              email: 'private@example.test',
            ),
      token(),
    );
    repository = Profiles();
    profile = ProfileProvider(repository, session);
    notifications = NotificationProvider(Notifications());
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: session),
          ChangeNotifierProvider.value(value: profile),
          ChangeNotifierProvider.value(value: notifications),
        ],
        child: const MaterialApp(home: Scaffold(appBar: AppBarForTest())),
      ),
    );
  }

  tearDown(() {
    profile.dispose();
    session.dispose();
    notifications.dispose();
  });

  testWidgets('shared header puts personal QR to the left of notifications', (
    tester,
  ) async {
    await mount(tester);
    expect(
      tester.getCenter(find.byTooltip('View Personal QR')).dx,
      lessThan(tester.getCenter(find.byIcon(Icons.notifications_outlined)).dx),
    );
    expect(tester.takeException(), isNull);
  });
  testWidgets(
    'opens one QR dialog with original name and only connection code payload',
    (tester) async {
      await mount(tester);
      await tester.tap(find.byTooltip('View Personal QR'));
      await tester.pumpAndSettle();
      expect(find.byType(AlertDialog), findsOneWidget);
      expect(find.text('Nguyễn Văn An'), findsOneWidget);
      expect(
        tester
            .widget<PersonalQrImage>(find.byType(PersonalQrImage))
            .connectionCode,
        'CODE1234',
      );
      expect(find.text('private@example.test'), findsNothing);
      await tester.tap(find.byTooltip('Close'));
      await tester.pumpAndSettle();
      expect(find.byType(AlertDialog), findsNothing);
    },
  );
  testWidgets('retries a missing profile code and closes the popup on logout', (
    tester,
  ) async {
    await mount(tester, cached: false);
    repository.fail = true;
    await tester.tap(find.byTooltip('View Personal QR'));
    await tester.pumpAndSettle();
    expect(find.textContaining('Unable to load profile'), findsOneWidget);
    expect(find.byType(QrImageView), findsNothing);
    repository.fail = false;
    await tester.tap(find.text('Retry'));
    await tester.pumpAndSettle();
    expect(
      tester
          .widget<PersonalQrImage>(find.byType(PersonalQrImage))
          .connectionCode,
      'CODE1234',
    );
    await session.signOut();
    await tester.pumpAndSettle();
    expect(find.byType(AlertDialog), findsNothing);
    expect(find.byType(QrImageView), findsNothing);
    expect(tester.takeException(), isNull);
  });
}

class AppBarForTest extends StatelessWidget implements PreferredSizeWidget {
  const AppBarForTest({super.key});
  @override
  Size get preferredSize => const Size.fromHeight(kToolbarHeight);
  @override
  Widget build(BuildContext context) => AppBar(
    title: const Text('Community SOS'),
    actions: const [NotificationBell()],
  );
}
