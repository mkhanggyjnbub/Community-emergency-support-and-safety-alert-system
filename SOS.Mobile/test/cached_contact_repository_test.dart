import 'package:community_emergency_sos/data/local/dao/contact_dao.dart';
import 'package:community_emergency_sos/data/repositories/cached_contact_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/models/contact_settings.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';

void main() {
  const user = UserModel(
    id: 'user-1',
    fullName: 'Mobile User',
    email: 'mobile@example.test',
  );
  final revision = DateTime.utc(2026, 10, 28);

  setUpAll(() {
    registerFallbackValue(user);
    registerFallbackValue(_identitySettings);
    registerFallbackValue(_currentSessionFallback);
    registerFallbackValue(const ContactSettings([], '', null));
  });

  test(
    'UT065-01 saveSettings validates and saves a matching revision',
    () async {
      final current = ContactSettings([_contact()], 'Old message', revision);
      final harness = _Harness(current);

      final saved = await harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': [
          {
            'contactId': 'contact-1',
            'contactName': ' Family ',
            'phoneNumber': '0901234567',
            'smsEnabled': true,
            'callEnabled': true,
            'shareLocation': true,
            'priorityOrder': 1,
          },
        ],
        'smsContent': 'Updated message',
      }, isCurrentSession: () => true);

      expect(saved.contacts.single.contactName, 'Family');
      expect(saved.contacts.single.callEnabled, isTrue);
      expect(saved.smsContent, 'Updated message');
    },
  );

  test(
    'UT065-02 saveSettings rejects a stale revision without changes',
    () async {
      final current = ContactSettings([_contact()], 'Old message', revision);
      final harness = _Harness(current);

      await expectLater(
        harness.repository.saveSettings(user, {
          'settingsUpdatedAt': DateTime.utc(2026, 10, 27).toIso8601String(),
          'contacts': const [],
        }, isCurrentSession: () => true),
        throwsA(
          isA<AppFailure>()
              .having((error) => error.kind, 'kind', FailureKind.conflict)
              .having(
                (error) => error.message,
                'message',
                'Settings have changed. Please reload before saving.',
              ),
        ),
      );
      expect(harness.committed, isFalse);
    },
  );

  test('BR081-01 loads local settings only for the signed-in owner', () async {
    final dao = _ContactDaoMock();
    final other = UserModel(
      id: 'user-2',
      fullName: 'Other User',
      email: 'other@example.test',
    );
    final owned = ContactSettings([_contact()], 'Mine', revision);
    final empty = ContactSettings(const [], '', null);
    when(() => dao.getSettings(user)).thenAnswer((_) async => owned);
    when(() => dao.getSettings(other)).thenAnswer((_) async => empty);
    final repository = CachedContactRepository(dao);

    expect(
      await repository.getSettings(user, isCurrentSession: () => true),
      same(owned),
    );
    expect(
      await repository.getSettings(other, isCurrentSession: () => true),
      same(empty),
    );
    verify(() => dao.getSettings(user)).called(1);
    verify(() => dao.getSettings(other)).called(1);
    verifyNoMoreInteractions(dao);
  });

  test(
    'rejects local results when the session changes during the read',
    () async {
      final dao = _ContactDaoMock();
      var current = true;
      when(() => dao.getSettings(user)).thenAnswer((_) async {
        current = false;
        return ContactSettings([_contact()], 'Private', revision);
      });
      final repository = CachedContactRepository(dao);

      await expectLater(
        repository.getSettings(user, isCurrentSession: () => current),
        throwsA(
          isA<AppFailure>().having(
            (failure) => failure.kind,
            'kind',
            FailureKind.unauthorized,
          ),
        ),
      );
    },
  );
  test('UT065-03 saveSettings rejects duplicate contact IDs', () async {
    final current = ContactSettings([_contact()], 'Old message', revision);
    final harness = _Harness(current);
    final duplicate = {
      'contactId': 'contact-1',
      'contactName': 'Family',
      'phoneNumber': '0901234567',
      'priorityOrder': 1,
    };

    await expectLater(
      harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': [duplicate, duplicate],
      }, isCurrentSession: () => true),
      throwsA(
        isA<AppFailure>()
            .having((error) => error.kind, 'kind', FailureKind.validation)
            .having(
              (error) => error.message,
              'message',
              'This contact already exists.',
            ),
      ),
    );
  });

  test('UT065-04 saveSettings rejects a stale contact ID', () async {
    final harness = _Harness(
      ContactSettings([_contact()], 'Old message', revision),
    );

    await expectLater(
      harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': const [
          {
            'contactId': 'missing-contact',
            'contactName': 'Missing',
            'phoneNumber': '0901234567',
            'priorityOrder': 1,
          },
        ],
      }, isCurrentSession: () => true),
      throwsA(
        isA<AppFailure>()
            .having((error) => error.kind, 'kind', FailureKind.notFound)
            .having(
              (error) => error.message,
              'message',
              'This contact no longer exists.',
            ),
      ),
    );
  });

  test(
    'UT065-05 saveSettings accepts SMS content at 2000 characters',
    () async {
      final harness = _Harness(ContactSettings(const [], '', revision));
      final content = List.filled(2000, 'x').join();

      final saved = await harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': const [],
        'smsContent': content,
      }, isCurrentSession: () => true);

      expect(saved.smsContent, hasLength(2000));
    },
  );

  test('UT066-01 createContact saves a valid trimmed contact', () async {
    final harness = _Harness(const ContactSettings([], '', null));

    final created = await harness.repository.createContact(
      user,
      ' Family ',
      '0901234567',
      isCurrentSession: () => true,
    );

    expect(created.contactName, 'Family');
    expect(created.phoneNumber, '0901234567');
    expect(created.priorityOrder, 1);
    expect(created.contactId, matches(RegExp(r'^[0-9a-f-]{36}$')));
  });

  test('UT066-02 createContact rejects an empty name', () async {
    final harness = _Harness(const ContactSettings([], '', null));

    await expectLater(
      harness.repository.createContact(
        user,
        '   ',
        '0901234567',
        isCurrentSession: () => true,
      ),
      _invalidContactFailure(),
    );
  });

  test('UT066-03 createContact rejects an invalid phone', () async {
    final harness = _Harness(const ContactSettings([], '', null));

    await expectLater(
      harness.repository.createContact(
        user,
        'Family',
        '123',
        isCurrentSession: () => true,
      ),
      _invalidContactFailure(),
    );
  });

  test('UT066-04 createContact rejects a duplicate phone', () async {
    final harness = _Harness(ContactSettings([_contact()], '', revision));

    await expectLater(
      harness.repository.createContact(
        user,
        'Second contact',
        ' 0901234567 ',
        isCurrentSession: () => true,
      ),
      throwsA(
        isA<AppFailure>()
            .having((error) => error.kind, 'kind', FailureKind.validation)
            .having(
              (error) => error.message,
              'message',
              'This phone number is already in your contact list.',
            ),
      ),
    );
  });

  test(
    'UT066-05 createContact accepts a 150-character name boundary',
    () async {
      final harness = _Harness(const ContactSettings([], '', null));
      final name = List.filled(150, 'a').join();

      final created = await harness.repository.createContact(
        user,
        name,
        '0901234567',
        isCurrentSession: () => true,
      );

      expect(created.contactName, hasLength(150));
    },
  );
}

ContactSettings _identitySettings(ContactSettings settings) => settings;

bool _currentSessionFallback() => true;

Matcher _invalidContactFailure() => throwsA(
  isA<AppFailure>()
      .having((error) => error.kind, 'kind', FailureKind.validation)
      .having(
        (error) => error.message,
        'message',
        'Enter a valid contact name and phone number.',
      ),
);

ContactModel _contact() => ContactModel(
  contactId: 'contact-1',
  contactName: 'Family',
  phoneNumber: '0901234567',
  notifyOnSos: true,
  smsEnabled: true,
  priorityOrder: 1,
  updatedAt: DateTime.utc(2026),
);

class _Harness {
  _Harness(this.current) {
    when(
      () => dao.changeSettings(
        any(),
        any(),
        isCurrentSession: any(named: 'isCurrentSession'),
      ),
    ).thenAnswer((invocation) async {
      final isCurrentSession =
          invocation.namedArguments[#isCurrentSession] as bool Function();
      if (!isCurrentSession()) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
        );
      }
      final change =
          invocation.positionalArguments[1]
              as ContactSettings Function(ContactSettings);
      final next = change(current);
      committed = true;
      return next;
    });
  }

  final ContactSettings current;
  final dao = _ContactDaoMock();
  bool committed = false;

  late final repository = CachedContactRepository(dao);
}

class _ContactDaoMock extends Mock implements ContactDao {}
