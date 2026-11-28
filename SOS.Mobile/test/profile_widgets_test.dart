import 'package:provider/provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'dart:io';
import 'dart:ui' as ui;

import 'package:material_ui/material_ui.dart';
import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/components/profile_widgets.dart';
import 'package:community_emergency_sos/presentation/screens/settings/personal_information_screen.dart';

class _ProfileSessionRepository extends Fake implements SessionRepository {}

Widget _personalInformation(UserModel user) =>
    ChangeNotifierProvider<SessionProvider>(
      create: (_) =>
          SessionProvider(_ProfileSessionRepository())..currentUser = user,
      child: const PersonalInformationScreen(),
    );

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUpAll(() async {
    final textFont = FontLoader('DM Sans')
      ..addFont(rootBundle.load('assets/fonts/DMSans-Variable.ttf'));
    final iconFont = FontLoader('MaterialIcons')
      ..addFont(rootBundle.load('fonts/MaterialIcons-Regular.otf'));
    await Future.wait([textFont.load(), iconFont.load()]);
  });
  for (final width in [320.0, 390.0]) {
    testWidgets(
      'profile cards fit width $width with large text and long DB values',
      (tester) async {
        tester.view.physicalSize = Size(width, 1000);
        tester.view.devicePixelRatio = 1;
        addTearDown(tester.view.resetPhysicalSize);
        addTearDown(tester.view.resetDevicePixelRatio);
        var actions = 0;
        const name = 'Nguyễn Minh An – Tên người dùng từ cơ sở dữ liệu';
        await tester.pumpWidget(
          MaterialApp(
            theme: AppTheme.light,
            home: MediaQuery(
              data: MediaQueryData(
                size: Size(width, 1000),
                textScaler: const TextScaler.linear(1.6),
              ),
              child: Scaffold(
                body: SingleChildScrollView(
                  child: Padding(
                    padding: const EdgeInsets.all(20),
                    child: Column(
                      children: [
                        ProfileEntrance(
                          child: ProfileIdentityCard(
                            user: const UserModel(
                              id: 'test',
                              fullName: name,
                              email: 'test@example.com',
                              avatarUrl: 'file:///not-an-avatar',
                            ),
                          ),
                        ),
                        const SizedBox(height: 24),
                        const ProfileSectionTitle(
                          title: 'Security & authentication',
                          icon: Icons.shield_outlined,
                        ),
                        ProfileActionTile(
                          icon: Icons.lock_reset,
                          title: 'Change Password',
                          subtitle:
                              'Update your account password and security preferences.',
                          onTap: () => actions++,
                        ),
                        ProfileActionTile(
                          key: const ValueKey('test-logout-tile'),
                          icon: Icons.logout,
                          title: 'Log out',
                          subtitle: 'Sign out of your account.',
                          isDestructive: true,
                          onTap: () {},
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            ),
          ),
        );
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull);
        expect(find.text(name), findsOneWidget);
        expect(find.text('test@example.com'), findsOneWidget);
        expect(find.text('Edit Profile'), findsNothing);
        await tester.ensureVisible(find.text('Change Password'));
        await tester.tap(find.text('Change Password'));
        expect(actions, 1);
        final logoutMaterial = tester.widget<Material>(
          find.descendant(
            of: find.byKey(const ValueKey('test-logout-tile')),
            matching: find.byType(Material),
          ),
        );
        final logoutShape = logoutMaterial.shape! as RoundedRectangleBorder;
        expect(logoutMaterial.color, Colors.white);
        expect(logoutShape.side.color, AppPalette.border);
        expect(logoutShape.side.width, 1);
        expect(tester.takeException(), isNull);
      },
    );
  }

  testWidgets('reduced motion shows content immediately', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: MediaQuery(
          data: MediaQueryData(disableAnimations: true),
          child: ProfileEntrance(child: Text('Ready')),
        ),
      ),
    );
    expect(find.text('Ready'), findsOneWidget);
    expect(
      find.descendant(
        of: find.byType(ProfileEntrance),
        matching: find.byType(TweenAnimationBuilder<double>),
      ),
      findsNothing,
    );
  });

  testWidgets('the whole profile card opens personal information', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(320, 640);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    var taps = 0;
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light,
        home: Scaffold(
          body: Padding(
            padding: const EdgeInsets.all(20),
            child: ProfileIdentityCard(
              user: const UserModel(
                id: 'test',
                fullName: 'Nguyễn Minh An',
                email: 'test@example.com',
                phoneNumber: '0901234567',
              ),
              onTap: () => taps++,
            ),
          ),
        ),
      ),
    );

    expect(find.text('Nguyễn Minh An'), findsOneWidget);
    expect(find.text('CUSTOMER'), findsOneWidget);
    expect(find.text('test@example.com'), findsOneWidget);
    expect(find.text('Customer'), findsNothing);
    expect(find.text('0 pts'), findsNothing);
    expect(find.text('Edit Profile'), findsNothing);
    expect(tester.takeException(), isNull);
    await tester.tapAt(
      tester
              .getRect(find.byKey(const ValueKey('profile-identity-card')))
              .topLeft +
          const Offset(12, 12),
    );
    await tester.pump();
    expect(taps, 1);

    await tester.tap(find.text('Nguyễn Minh An'));
    await tester.pump();
    expect(taps, 2);
  });

  for (final verified in [true, false]) {
    testWidgets('personal information displays eKYC status $verified', (
      tester,
    ) async {
      await tester.pumpWidget(
        MaterialApp(
          theme: AppTheme.light,
          home: _personalInformation(
            UserModel(
              id: 'ekyc-user',
              fullName: 'Demo',
              email: 'demo@example.test',
              isEkycVerified: verified,
            ),
          ),
        ),
      );
      expect(find.text('eKYC'), findsOneWidget);
      expect(find.text(verified ? 'Verified' : 'Not verified'), findsOneWidget);
    });
  }

  testWidgets('personal information opens on its own page', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light,
        home: _personalInformation(
          UserModel(
            id: 'test',
            fullName: 'Nguyễn Minh An',
            email: 'test@example.com',
            phoneNumber: '0901234567',
            userType: 'Customer',
            gender: 'Female',
            dateOfBirth: '2000-01-02T00:00:00',
            address: 'Hà Nội',
          ),
        ),
      ),
    );

    expect(find.text('Personal information'), findsNWidgets(2));
    expect(find.text('Full name'), findsOneWidget);
    expect(find.text('Nguyễn Minh An'), findsOneWidget);
    expect(find.text('0901234567'), findsOneWidget);
    expect(find.text('2000-01-02'), findsOneWidget);
    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('edit-personal-information')),
      200,
      scrollable: find.byType(Scrollable).first,
    );
    expect(
      find.byKey(const ValueKey('edit-personal-information')),
      findsOneWidget,
    );
  });

  testWidgets('Supporter personal information shows the original DB address', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light,
        home: _personalInformation(
          UserModel(
            id: 'supporter',
            fullName: 'Test',
            email: 'test@example.invalid',
            userType: 'Supporter',
            address: 'Vĩnh Long - Trà Ôn',
          ),
        ),
      ),
    );
    expect(find.text('Address'), findsOneWidget);
    expect(find.text('Vĩnh Long - Trà Ôn'), findsOneWidget);
  });

  testWidgets(
    'Profile identity card keeps address in personal information only',
    (tester) async {
      await tester.pumpWidget(
        MaterialApp(
          theme: AppTheme.light,
          home: const Scaffold(
            body: SingleChildScrollView(
              child: ProfileIdentityCard(
                user: UserModel(
                  id: 's',
                  fullName: 'Test',
                  email: 'test@example.invalid',
                  userType: 'Supporter',
                  address: 'Vĩnh Long - Trà Ôn',
                ),
              ),
            ),
          ),
        ),
      );
      expect(find.text('Address'), findsNothing);
      expect(find.text('Vĩnh Long - Trà Ôn'), findsNothing);
    },
  );

  testWidgets('profile visual preview', (tester) async {
    const output = String.fromEnvironment('PROFILE_PREVIEW_PATH');
    if (output.isEmpty) return;
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    final boundary = GlobalKey();
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light,
        home: RepaintBoundary(
          key: boundary,
          child: Scaffold(
            appBar: AppBar(
              title: const Text('Profile'),
              leading: const BackButton(),
            ),
            body: ListView(
              padding: const EdgeInsets.all(20),
              children: [
                ProfileIdentityCard(
                  user: const UserModel(
                    id: 'preview',
                    fullName: 'Nguyễn Minh An',
                    email: 'preview@example.com',
                    phoneNumber: '0901234567',
                    credibilityScore: 95,
                    userType: 'Supporter',
                  ),
                  onTap: () {},
                ),
                const SizedBox(height: 24),
                const ProfileSectionTitle(
                  title: 'SETTING',
                  icon: Icons.shield_outlined,
                ),
                const SizedBox(height: 12),
                ProfileActionTile(
                  icon: Icons.folder_copy_outlined,
                  title: 'Evidence Management',
                  subtitle: 'Review and manage your evidence',
                  onTap: () {},
                ),
                const SizedBox(height: 10),
                ProfileActionTile(
                  icon: Icons.lock_reset_outlined,
                  title: 'Change Password',
                  subtitle: 'Update your account password',
                  onTap: () {},
                ),
                const SizedBox(height: 10),
                ProfileActionTile(
                  icon: Icons.logout_rounded,
                  title: 'Log out',
                  subtitle: 'Sign out of your account.',
                  isDestructive: true,
                  onTap: () {},
                ),
              ],
            ),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(tester.takeException(), isNull);
    await tester.runAsync(() async {
      final image =
          await (boundary.currentContext!.findRenderObject()!
                  as RenderRepaintBoundary)
              .toImage(pixelRatio: 2);
      final data = await image.toByteData(format: ui.ImageByteFormat.png);
      await File(output).writeAsBytes(data!.buffer.asUint8List());
      image.dispose();
    });
  });
}
