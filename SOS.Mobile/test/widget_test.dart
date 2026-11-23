import 'package:community_emergency_sos/app/app.dart';
import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('keeps SOS status banners off the home screen', (tester) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );
    final provider = Provider.of<SosProvider>(
      tester.element(find.byType(MaterialApp)),
      listen: false,
    );

    provider.triggerState = SosTriggerState.error;
    provider.errorMessage = 'Không lấy được vị trí để tạo SOS.';
    provider.notifyListeners();
    await tester.pump();
    expect(find.text('Không lấy được vị trí để tạo SOS.'), findsNothing);

    provider.triggerState = SosTriggerState.saved;
    provider.errorMessage = null;
    provider.isSosActive = true;
    provider.syncState = SosSyncState.pending;
    provider.notifyListeners();
    await tester.pump();
    expect(
      find.text('SOS saved on this device. Sending to the server.'),
      findsNothing,
    );
    expect(find.text('STOP'), findsOneWidget);

    provider.recordingErrorMessage = 'Không thể bắt đầu ghi âm.';
    provider.emergencyContactMessage = 'Đã gửi SMS tới 1 liên hệ.';
    provider.notifyListeners();
    await tester.pump();
    expect(find.text('Không thể bắt đầu ghi âm.'), findsNothing);
    expect(find.text('Đã gửi SMS tới 1 liên hệ.'), findsNothing);
  });

  testWidgets('renders the application shell', (tester) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    expect(AppPalette.primary, const Color(0xFF32D267));
    expect(AppPalette.primaryDark, const Color(0xFF08783F));
    expect(AppPalette.ground, const Color(0xFFF3F8F5));
    expect(AppPalette.surface, const Color(0xFFFFFFFF));
    expect(AppPalette.primarySoft, const Color(0xFFE3F7EA));
    expect(HomePalette.primary, const Color(0xFFCFFF74));
    expect(HomePalette.primaryDark, const Color(0xFF2F3A1D));
    expect(find.text('SOS'), findsOneWidget);
    expect(find.text('Chat'), findsNothing);
    expect(find.text('Community SOS'), findsOneWidget);
    expect(find.text('Home'), findsOneWidget);
    expect(find.text('Map'), findsOneWidget);
    expect(find.text('Timer'), findsOneWidget);
    expect(find.text('Profile'), findsOneWidget);
    expect(find.text('Emergency numbers'), findsOneWidget);
    expect(find.text('Quick actions'), findsOneWidget);
    expect(find.text('Evidence'), findsOneWidget);
    expect(find.text('Rescue'), findsOneWidget);
    expect(find.text('SOS Tracking'), findsOneWidget);
    expect(find.text('Circle'), findsOneWidget);
    expect(find.text('Danger area nearby'), findsOneWidget);
    expect(find.text('Open the map to view nearby alerts'), findsOneWidget);
    expect(find.text('Stay close.\nStay safer.'), findsOneWidget);
    expect(find.byKey(const ValueKey('main-page-header')), findsOneWidget);
    expect(find.byType(AppHeaderBackground), findsOneWidget);
    expect(find.byKey(const ValueKey('home-safety-hero')), findsOneWidget);
    expect(find.byIcon(Icons.notifications_outlined), findsOneWidget);

    final sosCenter = tester.getCenter(find.text('SOS'));
    final screenHeight =
        tester.view.physicalSize.height / tester.view.devicePixelRatio;
    expect(sosCenter.dy, greaterThan(screenHeight * .82));
    expect(sosCenter.dy, lessThan(screenHeight * .98));
    final inactiveFace = tester.widget<DecoratedBox>(
      find.byKey(const ValueKey('main-sos-face')),
    );
    final inactiveDecoration = inactiveFace.decoration as BoxDecoration;
    expect(inactiveDecoration.color, isNull);
    final inactiveGradient = inactiveDecoration.gradient! as LinearGradient;
    expect(inactiveGradient.colors, const [
      Color(0xFFC5E97E),
      Color(0xFFA3CD59),
      Color(0xFF84B03A),
    ]);
    expect(inactiveGradient.stops, const [0, .52, 1]);

    final sosRing = tester.widget<AnimatedContainer>(
      find.byKey(const ValueKey('main-sos-position')),
    );
    final ringDecoration = sosRing.decoration as BoxDecoration;
    expect(sosRing.padding, const EdgeInsets.all(4));
    expect(
      ringDecoration.border,
      Border.all(color: const Color(0xFF65E444), width: 5),
    );

    final hero = tester.widget<Container>(
      find.byKey(const ValueKey('home-safety-hero')),
    );
    final heroDecoration = hero.decoration! as BoxDecoration;
    expect(heroDecoration.color, HomePalette.primaryGradientMiddle);
    expect(heroDecoration.gradient, isNull);
    final heroImage = tester.widget<Image>(
      find.byKey(const ValueKey('home-safety-hero-image')),
    );
    expect(
      (heroImage.image as AssetImage).assetName,
      'assets/images/community_safety_hero.png',
    );
    expect(
      tester.widget<Icon>(find.byIcon(Icons.child_care_rounded)).color,
      const Color(0xFF2563EB),
    );
    expect(
      tester.widget<Icon>(find.byIcon(Icons.local_fire_department)).color,
      const Color(0xFFF28C28),
    );
    expect(find.byIcon(Icons.crisis_alert_rounded), findsOneWidget);
    expect(
      tester
          .widget<Material>(find.byKey(const ValueKey('emergency-card-111')))
          .color,
      const Color(0xFFEEF5FF),
    );
    final emergencyBadge = tester.widget<Container>(
      find.byKey(const ValueKey('emergency-badge-111')),
    );
    expect(
      (emergencyBadge.decoration as BoxDecoration).color,
      const Color(0xFFDDEEFF),
    );
    final evidenceAction = tester.getRect(
      find.byKey(const ValueKey('quick-action-evidence')),
    );
    final rescueAction = tester.getRect(
      find.byKey(const ValueKey('quick-action-rescue')),
    );
    final sosStatusAction = tester.getRect(
      find.byKey(const ValueKey('quick-action-sos-status')),
    );
    final circleAction = tester.getRect(
      find.byKey(const ValueKey('quick-action-circle')),
    );
    expect(evidenceAction.width, rescueAction.width);
    expect(evidenceAction.height, 78);
    expect(rescueAction.left - evidenceAction.right, 12);
    expect(evidenceAction.top, rescueAction.top);
    expect(sosStatusAction.width, evidenceAction.width);
    expect(circleAction.width, rescueAction.width);
    expect(circleAction.left - sosStatusAction.right, 12);
    expect(sosStatusAction.left, evidenceAction.left);
    expect(circleAction.left, rescueAction.left);
    expect(sosStatusAction.top - evidenceAction.bottom, 12);
    expect(sosStatusAction.top, circleAction.top);
    expect(
      tester
          .widget<Icon>(
            find.byKey(const ValueKey('quick-action-evidence-icon')),
          )
          .color,
      const Color(0xFF1F3A14),
    );
    expect(
      tester
          .widget<Icon>(find.byKey(const ValueKey('quick-action-rescue-icon')))
          .color,
      const Color(0xFF1F3A14),
    );
    expect(
      tester
          .widget<Icon>(find.byKey(const ValueKey('quick-action-rescue-icon')))
          .icon,
      Icons.volunteer_activism_rounded,
    );
    expect(
      tester
          .widget<Icon>(
            find.byKey(const ValueKey('quick-action-sos-status-icon')),
          )
          .icon,
      Icons.track_changes_rounded,
    );
    final dangerCard = tester.getRect(
      find.byKey(const ValueKey('nearby-danger-card')),
    );
    expect(dangerCard.top, greaterThan(circleAction.bottom));
    expect(dangerCard.height, greaterThanOrEqualTo(66));
    expect(
      tester
          .widget<Icon>(find.byKey(const ValueKey('nearby-danger-icon')))
          .color,
      const Color(0xFFEE040B),
    );
    final dangerDecoration =
        tester
                .widget<Container>(
                  find.byKey(const ValueKey('nearby-danger-card')),
                )
                .decoration
            as BoxDecoration;
    expect((dangerDecoration.gradient! as LinearGradient).colors, const [
      Color(0xFFFEF2F1),
      Color(0xFFFEEEEE),
    ]);
    expect(dangerDecoration.border, Border.all(color: const Color(0xFFFCE3E2)));
    final dangerIconBackground = tester.widget<Container>(
      find.byKey(const ValueKey('nearby-danger-icon-background')),
    );
    expect(
      (dangerIconBackground.decoration as BoxDecoration).color,
      const Color(0xFFFEDFDF),
    );
    expect(
      tester
          .widget<Text>(find.byKey(const ValueKey('nearby-danger-title')))
          .style
          ?.color,
      const Color(0xFFF8272A),
    );
    expect(
      tester
          .widget<Text>(find.byKey(const ValueKey('nearby-danger-description')))
          .style
          ?.color,
      const Color(0xFF808294),
    );
    expect(
      tester
          .widget<Icon>(find.byKey(const ValueKey('nearby-danger-arrow')))
          .color,
      const Color(0xFFFB2531),
    );
    final sosPosition = tester.getRect(
      find.byKey(const ValueKey('main-sos-position')),
    );
    expect(sosPosition.width, 92);
    expect(sosPosition.height, 92);
  });

  testWidgets('SOS status action opens the active request tracker', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );
    final provider = Provider.of<SosProvider>(
      tester.element(find.byType(MaterialApp)),
      listen: false,
    );
    final createdAt = DateTime.utc(2026, 11, 4, 7, 30);
    provider
      ..isSosActive = true
      ..triggerState = SosTriggerState.saved
      ..syncState = SosSyncState.retryPending
      ..activeSosAccepted = false
      ..syncErrorMessage = 'No network connection. The app will retry.'
      ..activeSos = SosModel(
        id: '019a4f20-1234-7000-8000-123456789abc',
        ownerUserId: 'user-1',
        status: SosStatus.open,
        messageSnapshot: 'Please help me.',
        settingsSnapshot: const {},
        latitude: 10.776,
        longitude: 106.7,
        locationCapturedAt: createdAt,
        dangerLevel: 'high',
        createdAt: createdAt,
      )
      ..notifyListeners();
    await tester.pump();

    await tester.ensureVisible(
      find.byKey(const ValueKey('quick-action-sos-status')),
    );
    await tester.tap(find.byKey(const ValueKey('quick-action-sos-status')));
    await tester.pumpAndSettle();

    expect(find.text('SOS Tracking'), findsOneWidget);
    expect(find.text('Active SOS request'), findsNothing);
    expect(find.text('Waiting for connection'), findsNothing);
    expect(find.text('Request details'), findsNothing);
    expect(find.text('SOS saved on this device'), findsOneWidget);
    expect(find.byKey(const ValueKey('open-active-sos-map')), findsOneWidget);
  });

  testWidgets('SOS tracker shows when a supporter accepts the request', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );
    final provider = Provider.of<SosProvider>(
      tester.element(find.byType(MaterialApp)),
      listen: false,
    );
    final createdAt = DateTime.utc(2026, 11, 5, 8, 15);
    provider
      ..isSosActive = true
      ..triggerState = SosTriggerState.saved
      ..syncState = SosSyncState.success
      ..activeSosAccepted = true
      ..activeSupporterCount = 2
      ..latestSupporterName = 'Supporter B'
      ..activeSupporters = [
        SosTrackingSupporter(
          rescueRequestId: 'rescue-1',
          supporterUserId: 'supporter-1',
          supporterName: 'Supporter A',
          supporterAvatarUrl: 'https://example.test/supporter.jpg',
          supporterPhoneNumber: '0909123456',
          status: 'en_route',
          respondedAt: DateTime.now().subtract(const Duration(minutes: 4)),
        ),
        SosTrackingSupporter(
          rescueRequestId: 'rescue-2',
          supporterUserId: 'supporter-2',
          additionalRescueRequestId: 'additional-1',
          supporterName: 'Supporter B',
          status: 'accepted',
          respondedAt: DateTime.now(),
        ),
      ]
      ..activeAdditionalRescueRequests = [
        SosTrackingAdditionalRescueRequest(
          id: 'additional-1',
          requestingRescueRequestId: 'rescue-1',
          requestingSupporterUserId: 'supporter-1',
          reason: 'Need lifting assistance',
          requestedSupporterCount: 2,
          acceptedSupporterCount: 1,
          status: 'active',
          createdAt: createdAt,
          expiresAt: createdAt.add(const Duration(minutes: 15)),
        ),
      ]
      ..activeSos = SosModel(
        id: '019a4f20-1234-7000-8000-123456789abc',
        serverSosId: '019a4f20-1234-7000-8000-123456789abc',
        ownerUserId: 'user-1',
        status: SosStatus.open,
        messageSnapshot: 'Please help me.',
        settingsSnapshot: const {},
        latitude: 10.776,
        longitude: 106.7,
        locationCapturedAt: createdAt,
        dangerLevel: 'high',
        createdAt: createdAt,
      )
      ..notifyListeners();
    await tester.pump();

    await tester.ensureVisible(
      find.byKey(const ValueKey('quick-action-sos-status')),
    );
    await tester.tap(find.byKey(const ValueKey('quick-action-sos-status')));
    await tester.pumpAndSettle();

    expect(
      find.text('A community supporter accepted your SOS'),
      findsOneWidget,
    );
    expect(find.text('Supporters responding'), findsOneWidget);
    expect(find.text('2 responding'), findsOneWidget);
    expect(find.text('Primary support'), findsOneWidget);
    expect(find.text('Reinforcement'), findsOneWidget);
    expect(find.text('1/2 assigned'), findsOneWidget);
    expect(find.text('Need lifting assistance'), findsOneWidget);
    expect(find.text('Supporter A'), findsWidgets);
    expect(find.text('Supporter B'), findsWidgets);
    expect(find.text('0909123456'), findsOneWidget);
    expect(find.text('On the way'), findsOneWidget);
    expect(
      find.byKey(const ValueKey('call-supporter-rescue-1')),
      findsOneWidget,
    );
    final oldReport = find.byKey(const ValueKey('report-supporter-rescue-1'));
    final newReport = find.byKey(const ValueKey('report-supporter-rescue-2'));
    expect(tester.widget<TextButton>(oldReport).onPressed, isNotNull);
    expect(tester.widget<TextButton>(newReport).onPressed, isNull);
    expect(find.text('Available 3 minutes after acceptance.'), findsOneWidget);
    await tester.pumpWidget(const SizedBox.shrink());
  });

  testWidgets('opens the SOS countdown from the Timer navigation item', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    await tester.tap(find.text('Timer'));
    await tester.pump();

    expect(find.text('SOS countdown timer'), findsOneWidget);
    expect(find.text('Countdown timer'), findsOneWidget);
    expect(find.byKey(const Key('create-countdown-timer')), findsOneWidget);
  });

  testWidgets('profile exposes Community Credibility after navigation', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    await tester.tap(find.text('Profile'));
    await tester.pump();

    expect(
      find.byKey(const ValueKey('community-credibility-tile')),
      findsOneWidget,
    );
    expect(find.text('Community Credibility'), findsOneWidget);
  });

  testWidgets('keeps countdown green and uses red only for active SOS', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );
    final provider = Provider.of<SosProvider>(
      tester.element(find.byType(MaterialApp)),
      listen: false,
    );

    final inactiveFace = tester.widget<DecoratedBox>(
      find.byKey(const ValueKey('main-sos-face')),
    );
    final inactiveDecoration = inactiveFace.decoration as BoxDecoration;
    expect(inactiveDecoration.color, isNull);
    expect(inactiveDecoration.gradient, isA<LinearGradient>());

    provider.triggerState = SosTriggerState.countingDown;
    provider.countdown = 3;
    provider.notifyListeners();
    await tester.pump();

    final countdownFace = tester.widget<DecoratedBox>(
      find.byKey(const ValueKey('main-sos-face')),
    );
    final countdownDecoration = countdownFace.decoration as BoxDecoration;
    expect(countdownDecoration.color, isNull);
    expect(countdownDecoration.gradient, isA<LinearGradient>());
    final countdownRing = tester.widget<AnimatedContainer>(
      find.byKey(const ValueKey('main-sos-position')),
    );
    expect(
      (countdownRing.decoration as BoxDecoration).border,
      Border.all(color: const Color(0xFF65E444), width: 5),
    );

    provider.isSosActive = true;
    provider.triggerState = SosTriggerState.saved;
    provider.notifyListeners();
    await tester.pump();

    final activeFace = tester.widget<DecoratedBox>(
      find.byKey(const ValueKey('main-sos-face')),
    );
    final activeFaceDecoration = activeFace.decoration as BoxDecoration;
    expect(activeFaceDecoration.color, isNull);
    final activeGradient = activeFaceDecoration.gradient! as LinearGradient;
    expect(activeGradient.colors, const [Color(0xFFFF3B30), Color(0xFFD81E1E)]);

    final activeOuterRing2 = tester.widget<AnimatedContainer>(
      find.byKey(const ValueKey('main-sos-position')),
    );
    expect(
      (activeOuterRing2.decoration as BoxDecoration).color,
      const Color(0xFFFFE3E3),
    );
    final activeOuterRing1 = tester.widget<AnimatedContainer>(
      find.byKey(const ValueKey('main-sos-outer-ring-1')),
    );
    expect(
      (activeOuterRing1.decoration as BoxDecoration).color,
      const Color(0xFFFFC6C6),
    );
    final activeInnerRing = tester.widget<AnimatedContainer>(
      find.byKey(const ValueKey('main-sos-inner-ring')),
    );
    expect(
      (activeInnerRing.decoration as BoxDecoration).color,
      const Color(0xFFD81E1E),
    );
    expect(tester.widget<Text>(find.text('STOP')).style?.color, Colors.white);
  });

  testWidgets('shortcut overlay bubbles stay inside a phone viewport', (
    tester,
  ) async {
    tester.view.devicePixelRatio = 1;
    tester.view.physicalSize = const Size(390, 844);
    addTearDown(tester.view.resetDevicePixelRatio);
    addTearDown(tester.view.resetPhysicalSize);

    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    expect(tester.takeException(), isNull);

    final sosCenter = tester.getCenter(find.text('SOS'));
    final shortcutGesture = await tester.startGesture(sosCenter);
    await tester.pump();
    expect(find.byKey(const ValueKey('sos-shortcut-0')), findsOneWidget);
    await tester.pump(const Duration(milliseconds: 200));
    await shortcutGesture.moveBy(const Offset(0, -80));
    await tester.pump();

    expect(
      tester.getSize(find.byKey(const ValueKey('sos-shortcut-0'))),
      const Size(76, 80),
    );
    final viewport = Offset.zero & const Size(390, 844);
    for (final key in <String>[
      'sos-shortcut-0',
      'sos-shortcut-1',
      'sos-shortcut-2',
      'sos-shortcut-3',
      'sos-create-shortcut',
    ]) {
      expect(
        viewport.contains(tester.getRect(find.byKey(ValueKey(key))).topLeft),
        isTrue,
      );
      expect(
        viewport.contains(
          tester.getRect(find.byKey(ValueKey(key))).bottomRight,
        ),
        isTrue,
      );
    }
    expect(tester.takeException(), isNull);

    await shortcutGesture.cancel();
    await tester.pumpAndSettle();
  });

  testWidgets('pressing SOS reveals shortcuts and opens their creation page', (
    tester,
  ) async {
    await tester.pumpWidget(
      const SosApp(enableConnectivitySync: false, requireAuthentication: false),
    );

    final sosCenter = tester.getCenter(find.text('SOS'));
    final manageGesture = await tester.startGesture(sosCenter);
    await tester.pump();

    expect(find.text('Kéo để chọn'), findsNothing);
    expect(
      find.descendant(
        of: find.byKey(const ValueKey('sos-create-shortcut')),
        matching: find.text('Create'),
      ),
      findsOneWidget,
    );
    for (final (index, label) in <(int, String)>[
      (0, 'Family'),
      (1, 'Medical'),
      (2, 'Fire'),
      (3, 'Police'),
    ]) {
      expect(
        find.descendant(
          of: find.byKey(ValueKey('sos-shortcut-$index')),
          matching: find.text(label),
        ),
        findsOneWidget,
      );
    }

    await manageGesture.moveBy(const Offset(124, -62));
    await tester.pump();
    expect(tester.takeException(), isNull);
    await manageGesture.up();
    await tester.pumpAndSettle();
    expect(find.text('Create SOS Shortcut'), findsOneWidget);
    expect(
      find.text('Select a slot to replace with a new shortcut.'),
      findsOneWidget,
    );
    for (var index = 0; index < 4; index++) {
      expect(find.byKey(ValueKey('shortcut-slot-$index')), findsOneWidget);
    }

    await tester.ensureVisible(
      find.byKey(const ValueKey('replace-shortcut-0')),
    );
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('replace-shortcut-0')));
    await tester.pumpAndSettle();
    expect(
      tester
          .widget<TextFormField>(
            find.byKey(const ValueKey('shortcut-name-field')),
          )
          .controller!
          .text,
      isEmpty,
    );
    await tester.tap(find.byIcon(Icons.arrow_back_ios_new_rounded));
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const ValueKey('delete-shortcut-0')));
    await tester.pumpAndSettle();
    expect(find.byKey(const ValueKey('add-shortcut-slot-0')), findsOneWidget);

    await tester.tap(find.byKey(const ValueKey('add-shortcut-slot-0')));
    await tester.pumpAndSettle();
    expect(find.text('Create SOS Shortcut'), findsOneWidget);
    await tester.enterText(
      find.byKey(const ValueKey('shortcut-name-field')),
      'My Shortcut',
    );
    final notifyResponders = find.byKey(
      const ValueKey('shortcut-notify-contacts'),
    );
    await tester.scrollUntilVisible(
      notifyResponders,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(notifyResponders);
    await tester.pumpAndSettle();
    final notifySafetyCircle = find.byKey(
      const ValueKey('shortcut-notify-safety-circle'),
    );
    await tester.scrollUntilVisible(
      notifySafetyCircle,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(notifySafetyCircle);
    await tester.pumpAndSettle();
    final useContactSettings = find.byKey(
      const ValueKey('shortcut-use-contact-settings'),
    );
    await tester.scrollUntilVisible(
      useContactSettings,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    expect(useContactSettings, findsOneWidget);
    final submitShortcut = find.byKey(const ValueKey('submit-shortcut-editor'));
    await tester.scrollUntilVisible(
      submitShortcut,
      250,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.tap(submitShortcut);
    await tester.pumpAndSettle();
    expect(find.text('My Shortcut'), findsOneWidget);
    expect(find.text('Safety Circle'), findsOneWidget);

    await tester.drag(find.byType(ListView), const Offset(0, -1200));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('save-shortcut-slots')));
    await tester.pumpAndSettle();
    final provider = Provider.of<SosProvider>(
      tester.element(find.byType(MaterialApp)),
      listen: false,
    );
    expect(provider.shortcutErrorMessage, isNull);
    expect(provider.shortcuts.first?.name, 'My Shortcut');

    final savedShortcutGesture = await tester.startGesture(
      tester.getCenter(find.text('SOS')),
    );
    await tester.pump(const Duration(milliseconds: 320));
    expect(find.text('My Shortcut'), findsOneWidget);
    await savedShortcutGesture.up();
    await tester.pumpAndSettle();
    expect(find.text('My Shortcut'), findsNothing);
  });
}
