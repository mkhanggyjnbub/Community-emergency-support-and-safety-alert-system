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
import 'package:community_emergency_sos/services/device_contacts_service.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets(
    'first manual contact requires confirmation and cancellation is not remembered',
    (tester) async {
      final harness = await _pumpContacts(tester);

      await _enterContact(tester, 'Family', '0901234567');
      await tester.tap(find.byKey(const Key('add-contact-button')));
      await tester.pumpAndSettle();

      expect(_locationDialog, findsOneWidget);
      expect(harness.repository.saved.contacts, isEmpty);

      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(_locationDialog, findsNothing);
      expect(harness.repository.saved.contacts, isEmpty);

      await tester.tap(find.byKey(const Key('add-contact-button')));
      await tester.pumpAndSettle();
      expect(_locationDialog, findsOneWidget);
      await tester.tap(find.byKey(const Key('confirm-location-sharing-button')));
      await tester.pumpAndSettle();

      expect(harness.repository.saved.contacts, hasLength(1));
      expect(harness.repository.saved.contacts.single.shareLocation, isTrue);

      await _enterContact(tester, 'Second', '0912345678');
      await tester.tap(find.byKey(const Key('add-contact-button')));
      await tester.pumpAndSettle();
      expect(_locationDialog, findsNothing);
      expect(harness.repository.saved.contacts, hasLength(2));
    },
  );

  testWidgets('invalid manual contact never opens the notice', (tester) async {
    final harness = await _pumpContacts(tester);

    await tester.tap(find.byKey(const Key('add-contact-button')));
    await tester.pumpAndSettle();

    expect(_locationDialog, findsNothing);
    expect(harness.repository.saved.contacts, isEmpty);
  });

  testWidgets('importing the first valid device contact opens the notice', (
    tester,
  ) async {
    final device = _DeviceContacts([
      const DeviceContactChoice('Mom', '0901234567'),
    ]);
    final harness = await _pumpContacts(tester, device: device);

    await tester.tap(find.byKey(const Key('open-device-contacts-button')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Mom'));
    await tester.pumpAndSettle();

    expect(_locationDialog, findsOneWidget);
    expect(harness.repository.saved.contacts, isEmpty);
  });

  testWidgets('auto add confirms once before saving all eligible contacts', (
    tester,
  ) async {
    final device = _DeviceContacts([
      const DeviceContactChoice('Mom', '0901234567'),
      const DeviceContactChoice('Dad', '0912345678'),
      const DeviceContactChoice('Sister', '0934567890'),
      const DeviceContactChoice('Brother', '0945678901'),
      const DeviceContactChoice('Grandma', '0967890123'),
    ]);
    final harness = await _pumpContacts(tester, device: device);

    await tester.tap(find.byKey(const Key('suggest-family-button')));
    await tester.pumpAndSettle();

    expect(_locationDialog, findsOneWidget);
    expect(harness.repository.saved.contacts, isEmpty);
    await tester.tap(find.byKey(const Key('confirm-location-sharing-button')));
    await tester.pumpAndSettle();

    expect(_locationDialog, findsNothing);
    expect(harness.repository.saved.contacts, hasLength(5));
    expect(
      harness.repository.saved.contacts.every((item) => item.shareLocation),
      isTrue,
    );
  });

  testWidgets('auto add without eligible contacts does not open the notice', (
    tester,
  ) async {
    final device = _DeviceContacts([
      const DeviceContactChoice('Office', '0901234567'),
    ]);
    final harness = await _pumpContacts(tester, device: device);

    await tester.tap(find.byKey(const Key('suggest-family-button')));
    await tester.pumpAndSettle();

    expect(_locationDialog, findsNothing);
    expect(harness.repository.saved.contacts, isEmpty);
  });

  testWidgets('deleting the last contact makes the next add confirm again', (
    tester,
  ) async {
    final harness = await _pumpContacts(tester, initial: [_contact()]);

    await tester.tap(find.byTooltip('Delete contact'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Delete'));
    await tester.pumpAndSettle();
    expect(harness.repository.saved.contacts, isEmpty);

    await _enterContact(tester, 'New family', '0912345678');
    await tester.tap(find.byKey(const Key('add-contact-button')));
    await tester.pumpAndSettle();

    expect(_locationDialog, findsOneWidget);
    expect(harness.repository.saved.contacts, isEmpty);
  });
}

Finder get _locationDialog =>
    find.byKey(const Key('first-contact-location-sharing-dialog'));

Future<void> _enterContact(
  WidgetTester tester,
  String name,
  String phone,
) async {
  await tester.enterText(find.byKey(const Key('contact-name-field')), name);
  await tester.enterText(find.byKey(const Key('contact-phone-field')), phone);
}

Future<_Harness> _pumpContacts(
  WidgetTester tester, {
  List<ContactModel> initial = const [],
  _DeviceContacts? device,
}) async {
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
  final repository = _Contacts(initial);
  final contacts = ContactProvider(
    repository,
    session,
    deviceContacts: device,
  );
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
        home: ContactSettingsScreen(deviceContacts: device),
      ),
    ),
  );
  await tester.pumpAndSettle();
  return _Harness(repository);
}

ContactModel _contact() => ContactModel(
  contactId: 'contact-1',
  contactName: 'Existing family',
  phoneNumber: '0901234567',
  notifyOnSos: true,
  smsEnabled: true,
  priorityOrder: 1,
  updatedAt: DateTime.utc(2026),
);

class _Harness {
  const _Harness(this.repository);

  final _Contacts repository;
}

class _DeviceContacts extends DeviceContactsService {
  _DeviceContacts(this.contacts);

  final List<DeviceContactChoice> contacts;

  @override
  Future<List<DeviceContactChoice>> readContacts() async => contacts;
}

class _Contacts implements ContactRepository, ContactSettingsRepository {
  _Contacts(List<ContactModel> initial)
    : saved = ContactSettings(initial, 'Stored SMS content', DateTime.utc(2026));

  ContactSettings saved;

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
            contactId: draft['contactId'] as String? ?? 'contact-${draft.hashCode}',
            contactName: draft['contactName'] as String,
            phoneNumber: draft['phoneNumber'] as String?,
            notifyOnSos: true,
            smsEnabled: draft['smsEnabled'] as bool? ?? true,
            callEnabled: draft['callEnabled'] as bool? ?? false,
            shareLocation: draft['shareLocation'] as bool? ?? true,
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

class _UnusedNotifications implements NotificationRepository {
  @override
  Future<void> deleteNotification(String id) => throw UnimplementedError();

  @override
  dynamic noSuchMethod(Invocation invocation) =>
      throw StateError('Contact UI must not load notifications');
}
