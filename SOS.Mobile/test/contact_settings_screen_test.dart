import 'package:community_emergency_sos/app/routes.dart';
import 'package:community_emergency_sos/data/repositories/contact_repository.dart';
import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/models/contact_settings.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/contact/contact_settings_screen.dart';
import 'package:community_emergency_sos/providers/contact_provider.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('contact settings provides add, edit and confirmed removal', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(900, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    addTearDown(tester.view.resetViewInsets);
    final session = SessionProvider(LocalSessionRepository())
      ..currentUser = const UserModel(
        id: '018f47a0-7b7c-7000-8000-000000000001',
        fullName: 'Test',
        email: 'test@example.test',
      )
      ..state = SessionState.authenticated;
    final repository = _Contacts();
    final contacts = ContactProvider(repository, session);
    final notifications = NotificationProvider(_UnusedNotifications());
    addTearDown(contacts.dispose);
    addTearDown(session.dispose);
    addTearDown(notifications.dispose);
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: session),
          ChangeNotifierProvider.value(value: contacts),
          ChangeNotifierProvider.value(value: notifications),
        ],
        child: MaterialApp(
          routes: AppRoutes.routes,
          initialRoute: AppRoutes.contacts,
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.byType(ContactSettingsScreen), findsOneWidget);
    expect(find.text('Setting Contact'), findsOneWidget);
    expect(find.textContaining('Add, edit or delete contacts'), findsNothing);
    expect(find.textContaining('SMS selected:'), findsNothing);
    expect(
      tester.getTopLeft(find.byKey(const Key('add-contact-button'))).dy,
      lessThan(
        tester
            .getTopLeft(find.byKey(const Key('open-device-contacts-button')))
            .dy,
      ),
    );
    expect(
      tester.widget(find.byKey(const Key('suggest-family-button'))),
      isA<FilledButton>(),
    );

    await tester.enterText(
      find.byKey(const Key('sms-content-field')),
      'Unsaved SMS content',
    );
    await tester.enterText(
      find.byKey(const Key('contact-name-field')),
      'Family',
    );
    await tester.enterText(
      find.byKey(const Key('contact-phone-field')),
      '0901234567',
    );
    await tester.tap(find.text('+ Add number'));
    await tester.pumpAndSettle();
    expect(
      find.text('Location Sharing for Emergency Contacts'),
      findsOneWidget,
    );
    expect(repository.saved.contacts, isEmpty);
    await tester.tap(find.byKey(const Key('confirm-location-sharing-button')));
    await tester.pumpAndSettle();
    expect(find.text('Family'), findsOneWidget);
    expect(repository.saved.contacts.single.contactName, 'Family');
    expect(repository.saved.smsContent, 'Stored SMS content');
    expect(
      tester
          .widget<TextField>(find.byKey(const Key('sms-content-field')))
          .controller
          ?.text,
      'Unsaved SMS content',
    );
    expect(find.byType(SnackBar), findsNothing);

    await tester.tap(find.byKey(const Key('cancel-sms-content-button')));
    await tester.pumpAndSettle();
    expect(
      tester
          .widget<TextField>(find.byKey(const Key('sms-content-field')))
          .controller
          ?.text,
      'Stored SMS content',
    );
    await tester.enterText(
      find.byKey(const Key('sms-content-field')),
      'Saved SMS content',
    );
    await tester.tap(find.byKey(const Key('save-sms-content-button')));
    await tester.pumpAndSettle();
    expect(repository.saved.smsContent, 'Saved SMS content');
    expect(find.byType(SnackBar), findsNothing);

    await tester.tap(find.byTooltip('Edit contact'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextFormField).first, 'Family edited');
    await tester.tap(find.text('Apply'));
    await tester.pumpAndSettle();
    expect(find.text('Family edited'), findsOneWidget);
    expect(repository.saved.contacts.single.contactName, 'Family edited');

    await tester.tap(find.byTooltip('Delete contact'));
    await tester.pumpAndSettle();
    await tester.tap(
      find.descendant(
        of: find.byType(AlertDialog),
        matching: find.text('Cancel'),
      ),
    );
    await tester.pumpAndSettle();
    expect(repository.saved.contacts, hasLength(1));
    await tester.tap(find.byTooltip('Delete contact'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Delete'));
    await tester.pumpAndSettle();
    expect(repository.saved.contacts, isEmpty);
    expect(find.text('Family edited'), findsNothing);

    await tester.ensureVisible(find.byKey(const Key('sms-content-field')));
    await tester.showKeyboard(find.byKey(const Key('sms-content-field')));
    tester.view.viewInsets = const FakeViewPadding(bottom: 500);
    await tester.pumpAndSettle();
    expect(
      tester
          .getBottomRight(find.byKey(const Key('save-sms-content-button')))
          .dy,
      lessThanOrEqualTo(tester.view.physicalSize.height - 500),
    );
  });
}

class _UnusedNotifications implements NotificationRepository {
  @override
  Future<void> deleteNotification(String id) => throw UnimplementedError();

  @override
  dynamic noSuchMethod(Invocation invocation) =>
      throw StateError('Contact UI must not load notifications');
}

class _Contacts implements ContactRepository, ContactSettingsRepository {
  ContactSettings saved = ContactSettings([], 'Stored SMS content', null);

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => saved.contacts;

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => saved;

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) async {
    saved = ContactSettings(
      [
        for (final draft in body['contacts'] as List)
          ContactModel(
            contactId: draft['contactId'] as String? ?? 'local-contact',
            contactName: draft['contactName'] as String,
            phoneNumber: draft['phoneNumber'] as String?,
            notifyOnSos: true,
            smsEnabled: draft['smsEnabled'] as bool,
            callEnabled: draft['callEnabled'] as bool,
            shareLocation: draft['shareLocation'] as bool,
            priorityOrder: draft['priorityOrder'] as int,
            updatedAt: DateTime.utc(2026),
          ),
      ],
      body['smsContent'] as String,
      DateTime.now().toUtc(),
    );
    return saved;
  }
}
