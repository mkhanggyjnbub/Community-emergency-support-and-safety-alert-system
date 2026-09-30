import 'dart:async';
import 'dart:io';

import 'package:community_emergency_sos/data/local/dao/contact_dao.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/contact_api.dart';
import 'package:community_emergency_sos/data/repositories/cached_contact_repository.dart';
import 'package:community_emergency_sos/data/repositories/contact_repository.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/contact_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/services/secure_storage_service.dart';
import 'package:community_emergency_sos/services/storage_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const alice = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000001',
    fullName: 'Alice',
    email: 'alice@example.test',
  );
  const bob = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000002',
    fullName: 'Bob',
    email: 'bob@example.test',
    userType: 'Supporter',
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

  test('offline fallback preserves a previously loaded empty list', () async {
    final dao = ContactDao(LocalDatabase.shared);
    await dao.replaceForOwner(alice, []);
    final repository = CachedContactRepository(
      dao,
      _ContactApiFake()..failure = const SocketException('offline'),
    );

    expect(
      await repository.getContacts(alice, isCurrentSession: () => true),
      isEmpty,
    );
  });

  test(
    'offline fallback returns cached contacts only for their owner',
    () async {
      final dao = ContactDao(LocalDatabase.shared);
      await dao.replaceForOwner(alice, [aliceContact]);
      final repository = CachedContactRepository(
        dao,
        _ContactApiFake()..failure = const SocketException('offline'),
      );

      expect(
        (await repository.getContacts(
          alice,
          isCurrentSession: () => true,
        )).single.contactName,
        'Alice emergency',
      );
      await expectLater(
        repository.getContacts(bob, isCurrentSession: () => true),
        throwsA(isA<Exception>()),
      );
    },
  );

  test('session switch prevents an old response from entering cache', () async {
    final dao = ContactDao(LocalDatabase.shared);
    final response = Completer<List<ContactModel>>();
    final api = _ContactApiFake()..pending = response;
    final repository = CachedContactRepository(dao, api);
    var current = true;

    final request = repository.getContacts(
      alice,
      isCurrentSession: () => current,
    );
    current = false;
    response.complete([aliceContact]);

    await expectLater(request, throwsA(isA<Exception>()));
    expect(await dao.getByOwner(alice.id), isEmpty);
  });

  test('provider clears old contact state when account changes', () async {
    final session = _SessionFake()..setUser(alice);
    final repository = _ContactRepositoryFake([aliceContact]);
    final provider = ContactProvider(repository, session);

    await provider.load(alice);
    expect(provider.contacts, hasLength(1));
    session.setUser(bob);
    expect(provider.contacts, isEmpty);
    expect(provider.state, ContactLoadState.idle);
    provider.dispose();
    session.dispose();
  });
}

class _ContactApiFake extends ContactApi {
  _ContactApiFake() : super(ApiClient());

  Object? failure;
  Completer<List<ContactModel>>? pending;

  @override
  Future<List<ContactModel>> getContacts() async {
    if (failure != null) throw failure!;
    return pending?.future ?? [];
  }
}

class _SessionFake extends SessionProvider {
  _SessionFake() : super(StorageService(), SecureStorageService());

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

  final List<ContactModel> result;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => result;
}
