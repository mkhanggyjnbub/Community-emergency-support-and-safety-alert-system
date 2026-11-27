import 'dart:async';

import 'package:community_emergency_sos/data/local/dao/app_user_cache_dao.dart';
import 'package:community_emergency_sos/data/local/dao/contact_dao.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/repositories/cached_contact_repository.dart';
import 'package:community_emergency_sos/data/repositories/contact_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/models/contact_settings.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/contact_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const alice = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000001',
    fullName: 'Alice',
    email: 'alice@example.test',
    contentTemplate: 'Alice SOS',
  );
  const bob = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000002',
    fullName: 'Bob',
    email: 'bob@example.test',
    userType: 'Supporter',
    contentTemplate: 'Bob SOS',
  );
  final aliceContact = ContactModel(
    contactId: '018f47a0-7b7c-7000-8000-000000000011',
    contactName: 'Alice emergency',
    phoneNumber: '+84901234567',
    notifyOnSos: true,
    priorityOrder: 1,
    updatedAt: DateTime.utc(2026),
  );

  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  setUp(() async {
    await LocalDatabase.shared.close();
    final db = await LocalDatabase.shared.instance;
    await db.delete('contact_cache');
    await db.delete('contact_cache_state');
    await db.delete('app_user_cache');
  });

  tearDown(() => LocalDatabase.shared.close());

  test('mobile model reads the backend camelCase response', () {
    final contact = ContactModel.fromJson({
      'contactId': aliceContact.contactId,
      'contactName': 'Alice emergency',
      'phoneNumber': '+84901234567',
      'email': null,
      'notifyOnSos': true,
      'priorityOrder': 1,
      'updatedAt': '2026-01-01T00:00:00Z',
    });

    expect(contact.contactName, aliceContact.contactName);
    expect(contact.phoneNumber, aliceContact.phoneNumber);
    expect(contact.notifyOnSos, isTrue);
    expect(contact.updatedAt.isUtc, isTrue);
  });

  test('cache reads only the active owner and replaces stale rows', () async {
    final dao = ContactDao(LocalDatabase.shared);
    await dao.replaceForOwner(alice, [aliceContact]);
    expect(
      (await dao.getByOwner(alice.id)).single.contactName,
      'Alice emergency',
    );
    expect(await dao.getByOwner(bob.id), isEmpty);

    await dao.replaceForOwner(alice, []);
    expect(await dao.getByOwner(alice.id), isEmpty);
    expect(await dao.hasSnapshot(alice.id), isTrue);
  });

  test('SQLite preserves a previously loaded empty list', () async {
    final dao = ContactDao(LocalDatabase.shared);
    await dao.replaceForOwner(alice, []);
    final repository = CachedContactRepository(dao);

    expect(
      await repository.getContacts(alice, isCurrentSession: () => true),
      isEmpty,
    );
  });

  test('SQLite returns contacts only for their owner', () async {
    final dao = ContactDao(LocalDatabase.shared);
    await dao.replaceForOwner(alice, [aliceContact]);
    final repository = CachedContactRepository(dao);

    expect(
      (await repository.getContacts(
        alice,
        isCurrentSession: () => true,
      )).single.contactName,
      'Alice emergency',
    );
    expect(
      await repository.getContacts(bob, isCurrentSession: () => true),
      isEmpty,
    );
  });

  test('session switch rejects an in-flight local read', () async {
    final dao = ContactDao(LocalDatabase.shared);
    final repository = CachedContactRepository(dao);
    var current = true;

    final request = repository.getContacts(
      alice,
      isCurrentSession: () => current,
    );
    current = false;

    await expectLater(request, throwsA(isA<Exception>()));
    expect(await dao.getByOwner(alice.id), isEmpty);
  });

  test('provider clears old contact state when account changes', () async {
    final session = _SessionFake()..setUser(alice);
    final repository = _ContactRepositoryFake({
      alice.id: [aliceContact],
      bob.id: [],
    });
    final provider = ContactProvider(repository, session);

    await provider.load(alice);
    expect(provider.contacts, hasLength(1));
    session.setUser(bob);
    expect(provider.contacts, isEmpty);
    expect(provider.state, ContactLoadState.loading);
    await provider.load(bob);
    expect(provider.state, ContactLoadState.loaded);
    expect(provider.contacts, isEmpty);
    provider.dispose();
    session.dispose();
  });

  test('background load cannot overwrite a contact save in progress', () async {
    final session = _SessionFake()..setUser(alice);
    final repository = _BlockingContactRepository(
      ContactSettings([aliceContact], 'SOS', DateTime.utc(2026, 1, 1)),
    );
    final provider = ContactProvider(repository, session);
    addTearDown(provider.dispose);
    addTearDown(session.dispose);

    await provider.load(alice);
    final readsBeforeSave = repository.settingsReads;
    final save = provider.save(const []);
    await repository.saveStarted.future;

    await provider.load(alice);
    expect(repository.settingsReads, readsBeforeSave);

    repository.saved.complete(
      ContactSettings(const [], 'SOS', DateTime.utc(2026, 1, 2)),
    );
    await save;
    expect(provider.contacts, isEmpty);
  });

  test(
    'first local save supports CRUD, restart and account isolation',
    () async {
      final dao = ContactDao(LocalDatabase.shared);
      final repository = CachedContactRepository(dao);
      final session = _SessionFake()..setUser(alice);
      final provider = ContactProvider(repository, session);
      addTearDown(provider.dispose);
      addTearDown(session.dispose);

      await provider.load(alice);
      expect(provider.state, ContactLoadState.loaded);
      expect(provider.settingsUpdatedAt, isNull);
      await provider.save([
        {
          'contactName': 'Family',
          'phoneNumber': '0901234567',
          'smsEnabled': true,
          'callEnabled': true,
          'shareLocation': true,
          'priorityOrder': 1,
        },
      ]);
      final id = provider.contacts.single.contactId;
      expect(provider.settingsUpdatedAt, isNotNull);
      expect(session.currentUser!.contentTemplate, 'Alice SOS');
      expect(
        (await AppUserCacheDao(
          LocalDatabase.shared,
        ).getById(alice.id))!.contentTemplate,
        'Alice SOS',
      );

      await provider.save([
        {
          'contactId': id,
          'contactName': 'Family edited',
          'phoneNumber': '0912345678',
        },
      ]);
      await LocalDatabase.shared.close();
      await provider.load(alice);
      final saved = provider.contacts.single;
      expect(saved.contactId, id);
      expect(saved.contactName, 'Family edited');
      expect(saved.phoneNumber, '0912345678');
      expect(saved.smsEnabled, isTrue);
      expect(saved.callEnabled, isTrue);
      expect(saved.shareLocation, isTrue);
      session.setUser(bob);
      await provider.load(bob);
      expect(provider.contacts, isEmpty);
      await provider.save([]);
      expect((await dao.getSettings(alice)).smsContent, 'Alice SOS');

      session.setUser(alice);
      await provider.load(alice);
      await provider.save([]);
      await LocalDatabase.shared.close();
      expect(await dao.getByOwner(alice.id), isEmpty);
      expect((await dao.getSettings(bob)).smsContent, 'Bob SOS');
      final db = await LocalDatabase.shared.instance;
      final states = await db.query('contact_cache_state');
      expect(states, hasLength(2));
      expect(states.map((row) => row['pending_sync']), everyElement(0));
    },
  );

  test('stale local revision cannot overwrite a newer contact edit', () async {
    final repository = CachedContactRepository(
      ContactDao(LocalDatabase.shared),
    );
    final created = await repository.createContact(
      alice,
      'Family',
      '0901234567',
      isCurrentSession: () => true,
    );
    final stale = await repository.getSettings(
      alice,
      isCurrentSession: () => true,
    );
    await repository.updateContact(
      alice,
      created.contactId,
      'Updated',
      '0912345678',
      isCurrentSession: () => true,
    );
    await expectLater(
      repository.saveSettings(alice, {
        'settingsUpdatedAt': stale.settingsUpdatedAt!.toIso8601String(),
        'contacts': [],
      }, isCurrentSession: () => true),
      throwsA(
        isA<AppFailure>().having((e) => e.kind, 'kind', FailureKind.conflict),
      ),
    );
    expect(
      (await repository.getContacts(
        alice,
        isCurrentSession: () => true,
      )).single.contactName,
      'Updated',
    );
    await expectLater(
      repository.deleteContact(
        bob,
        created.contactId,
        isCurrentSession: () => true,
      ),
      throwsA(
        isA<AppFailure>().having((e) => e.kind, 'kind', FailureKind.notFound),
      ),
    );
    await repository.deleteContact(
      alice,
      created.contactId,
      isCurrentSession: () => true,
    );
    expect(
      await repository.getContacts(alice, isCurrentSession: () => true),
      isEmpty,
    );
  });

  test('BR090-01 rejects invalid and duplicate contact edits', () async {
    final repository = CachedContactRepository(
      ContactDao(LocalDatabase.shared),
    );
    bool sessionIsCurrent() => true;
    final target = await repository.createContact(
      alice,
      'Family',
      '0901234567',
      isCurrentSession: sessionIsCurrent,
    );
    await repository.createContact(
      alice,
      'Neighbor',
      '0912345678',
      isCurrentSession: sessionIsCurrent,
    );
    for (final (name, phone) in [
      ('   ', '0901234567'),
      ('Family', '12345'),
      ('Family', '+84912345678'),
    ]) {
      await expectLater(
        repository.updateContact(
          alice,
          target.contactId,
          name,
          phone,
          isCurrentSession: sessionIsCurrent,
        ),
        throwsA(
          isA<AppFailure>().having(
            (error) => error.kind,
            'kind',
            FailureKind.validation,
          ),
        ),
      );
      final contacts = await repository.getContacts(
        alice,
        isCurrentSession: sessionIsCurrent,
      );
      expect(contacts, hasLength(2));
      final unchanged = contacts.singleWhere(
        (contact) => contact.contactId == target.contactId,
      );
      expect(unchanged.contactName, 'Family');
      expect(unchanged.phoneNumber, target.phoneNumber);
    }
  });

  test('BR091-01 preserves contact identity and options on edit', () async {
    final dao = ContactDao(LocalDatabase.shared);
    final repository = CachedContactRepository(dao);
    final seeded = ContactModel(
      contactId: aliceContact.contactId,
      contactName: 'Family',
      phoneNumber: '0901234567',
      notifyOnSos: true,
      smsEnabled: false,
      callEnabled: true,
      shareLocation: true,
      priorityOrder: 1,
      updatedAt: DateTime.utc(2026),
    );
    await dao.replaceForOwner(alice, [seeded]);

    final updated = await repository.updateContact(
      alice,
      seeded.contactId,
      '  Updated Family  ',
      '0912345678',
      isCurrentSession: () => true,
    );
    expect(updated.contactName, 'Updated Family');
    expect(updated.phoneNumber, '0912345678');
    expect(updated.contactId, seeded.contactId);
    expect(updated.smsEnabled, seeded.smsEnabled);
    expect(updated.callEnabled, seeded.callEnabled);
    expect(updated.shareLocation, seeded.shareLocation);
    expect(updated.priorityOrder, seeded.priorityOrder);
  });

  test(
    'BR092-01 limits deletion to the owner and preserves local accounts',
    () async {
      final dao = ContactDao(LocalDatabase.shared);
      final accounts = AppUserCacheDao(LocalDatabase.shared);
      final repository = CachedContactRepository(dao);
      await accounts.upsert(bob);
      await dao.replaceForOwner(alice, [aliceContact]);

      await expectLater(
        repository.deleteContact(
          bob,
          aliceContact.contactId,
          isCurrentSession: () => true,
        ),
        throwsA(
          isA<AppFailure>().having(
            (error) => error.kind,
            'kind',
            FailureKind.notFound,
          ),
        ),
      );
      expect(
        (await dao.getByOwner(alice.id)).single.contactId,
        aliceContact.contactId,
      );
      await repository.deleteContact(
        alice,
        aliceContact.contactId,
        isCurrentSession: () => true,
      );
      expect(await dao.getByOwner(alice.id), isEmpty);
      expect((await accounts.getById(alice.id))?.id, alice.id);
      expect((await accounts.getById(bob.id))?.id, bob.id);
    },
  );

  test('provider can save an explicit resubmission after reloading', () async {
    final firstRevision = DateTime.utc(2026, 1, 1);
    final latestRevision = DateTime.utc(2026, 1, 2);
    final savedRevision = DateTime.utc(2026, 1, 3);
    final session = _SessionFake()..setUser(alice);
    final repository = _ConflictContactRepository(
      initial: ContactSettings([aliceContact], 'old', firstRevision),
      latest: ContactSettings(const [], 'server', latestRevision),
      saved: ContactSettings([aliceContact], 'mine', savedRevision),
    );
    final provider = ContactProvider(repository, session);
    await provider.load(alice);

    final draft = [
      {
        'contactId': aliceContact.contactId,
        'contactName': aliceContact.contactName,
        'phoneNumber': aliceContact.phoneNumber,
        'smsEnabled': true,
        'callEnabled': false,
        'priorityOrder': 0,
      },
    ];
    await expectLater(
      provider.save(draft),
      throwsA(
        isA<AppFailure>().having(
          (error) => error.kind,
          'kind',
          FailureKind.conflict,
        ),
      ),
    );
    expect(repository.submittedRevisions, [firstRevision]);

    repository.useLatestRevision = true;
    await provider.load(alice);
    await provider.save([
      {...draft.single, 'contactId': null},
    ]);

    expect(repository.submittedRevisions, [firstRevision, latestRevision]);
    expect(repository.submittedBodies.last['contacts'], [
      {
        'contactId': null,
        'contactName': aliceContact.contactName,
        'phoneNumber': aliceContact.phoneNumber,
        'smsEnabled': true,
        'callEnabled': false,
        'priorityOrder': 0,
      },
    ]);
    expect(provider.settingsUpdatedAt, savedRevision);
    provider.dispose();
    session.dispose();
  });

  test('provider does not silently retry a contact conflict', () async {
    final revision = DateTime.utc(2026, 1, 1);
    final session = _SessionFake()..setUser(alice);
    final repository = _ConflictContactRepository(
      initial: ContactSettings([aliceContact], 'old', revision),
      latest: ContactSettings([aliceContact], 'server', revision),
      saved: ContactSettings([aliceContact], 'mine', revision),
    );
    final provider = ContactProvider(repository, session);
    await provider.load(alice);

    await expectLater(
      provider.save(const []),
      throwsA(
        isA<AppFailure>().having(
          (error) => error.kind,
          'kind',
          FailureKind.conflict,
        ),
      ),
    );
    expect(repository.submittedRevisions, [revision]);
    provider.dispose();
    session.dispose();
  });
}

class _SessionFake extends SessionProvider {
  _SessionFake() : super(LocalSessionRepository());

  void setUser(UserModel? user) {
    currentUser = user;
    state = user == null
        ? SessionState.unauthenticated
        : SessionState.authenticated;
    notifyListeners();
  }
}

class _ContactRepositoryFake implements ContactRepository {
  _ContactRepositoryFake(this.result);

  final Map<String, List<ContactModel>> result;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => result[user.id] ?? [];
}

class _BlockingContactRepository
    implements ContactRepository, ContactSettingsRepository {
  _BlockingContactRepository(this.initial);

  final ContactSettings initial;
  final saveStarted = Completer<void>();
  final saved = Completer<ContactSettings>();
  var settingsReads = 0;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => initial.contacts;

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async {
    settingsReads++;
    return initial;
  }

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) async {
    saveStarted.complete();
    return saved.future;
  }
}

class _ConflictContactRepository
    implements ContactRepository, ContactSettingsRepository {
  _ConflictContactRepository({
    required this.initial,
    required this.latest,
    required this.saved,
  });

  final ContactSettings initial;
  final ContactSettings latest;
  final ContactSettings saved;
  final List<DateTime> submittedRevisions = [];
  final List<Map<String, dynamic>> submittedBodies = [];
  bool useLatestRevision = false;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => initial.contacts;

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => useLatestRevision ? latest : initial;

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) async {
    submittedBodies.add(body);
    submittedRevisions.add(DateTime.parse(body['settingsUpdatedAt'] as String));
    if (submittedRevisions.length == 1) {
      throw const AppFailure(FailureKind.conflict, 'Conflict');
    }
    return saved;
  }
}
