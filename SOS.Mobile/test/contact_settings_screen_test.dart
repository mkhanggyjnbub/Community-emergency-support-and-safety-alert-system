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
    await tester.enterText(find.byType(TextField).at(0), 'Family');
    await tester.enterText(find.byType(TextField).at(1), '0901234567');
    await tester.tap(find.text('+ Add number'));
    await tester.pumpAndSettle();
    expect(find.text('Family'), findsOneWidget);
    expect(repository.saved.contacts.single.contactName, 'Family');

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
  ContactSettings saved = ContactSettings([], '', null);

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
