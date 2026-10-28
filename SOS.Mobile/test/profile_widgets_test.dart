import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/components/profile_widgets.dart';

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
        var edits = 0;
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
                            onEdit: () => edits++,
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
        await tester.ensureVisible(find.text('Edit Profile'));
        await tester.tap(find.text('Edit Profile'));
        expect(edits, 1);
        await tester.ensureVisible(find.text('Change Password'));
        await tester.tap(find.text('Change Password'));
        expect(actions, 1);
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
                    credibilityScore: 95,
                    userType: 'Supporter',
                  ),
                  onEdit: () {},
                ),
                const SizedBox(height: 24),
                const ProfileSectionTitle(
                  title: 'Security & authentication',
                  icon: Icons.shield_outlined,
                ),
                const SizedBox(height: 12),
                ProfileActionTile(
                  icon: Icons.lock_reset_outlined,
                  title: 'Change Password',
                  subtitle: 'Update your account password',
                  onTap: () {},
                ),
                const SizedBox(height: 10),
                ProfileActionTile(
                  icon: Icons.notifications_outlined,
                  title: 'Notifications',
                  subtitle: 'View alerts and notification details.',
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
