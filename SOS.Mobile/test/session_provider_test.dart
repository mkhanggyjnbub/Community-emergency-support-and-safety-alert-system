import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  const user = UserModel(
    id: 'user-1',
    fullName: 'Test User',
    email: 'test@example.com',
    phoneNumber: '0900000000',
  );

  test('restores an authenticated session through repository', () async {
    final repository = _FakeSessionRepository(user: user, token: 'token');
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);

    await provider.initialize();

    expect(provider.state, SessionState.authenticated);
    expect(provider.currentUser, user);
    expect(provider.errorMessage, isNull);
  });

  test('exposes repository initialization failure as error state', () async {
    final provider = SessionProvider(_FakeSessionRepository(shouldFail: true));
    addTearDown(provider.dispose);

    await provider.initialize();

    expect(provider.state, SessionState.error);
    expect(provider.currentUser, isNull);
    expect(provider.errorMessage, isNotEmpty);
  });

  test('sign out clears the repository and provider state', () async {
    final repository = _FakeSessionRepository(user: user, token: 'token');
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);
    await provider.initialize();

    await provider.signOut();

    expect(repository.didClear, isTrue);
    expect(provider.state, SessionState.unauthenticated);
    expect(provider.currentUser, isNull);
  });

  test('updates and exposes the Safety Circle notification setting', () async {
    final repository = _FakeSessionRepository(user: user, token: 'token');
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);
    await provider.initialize();

    await provider.updateSosSettings(
      message: 'Emergency',
      autoRecordEvidence: false,
      notifyContacts: true,
      notifySafetyCircle: true,
      useContactSettings: true,
    );

    expect(provider.currentUser?.notifySafetyCircle, isTrue);
  });
}

class _FakeSessionRepository implements SessionRepository {
  _FakeSessionRepository({this.user, this.token, this.shouldFail = false});

  UserModel? user;
  String? token;
  final bool shouldFail;
  bool didClear = false;

  @override
  Future<void> clearSession() async {
    didClear = true;
    user = null;
    token = null;
  }

  @override
  Future<void> establishSession(UserModel user, String accessToken) async {
    this.user = user;
    token = accessToken;
  }

  @override
  Future<String?> readAccessToken() async {
    if (shouldFail) throw StateError('Storage unavailable');
    return token;
  }

  @override
  Future<UserModel?> readCurrentUser() async {
    if (shouldFail) throw StateError('Storage unavailable');
    return user;
  }

  @override
  Future<UserModel?> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
    required bool notifyContacts,
    required bool notifySafetyCircle,
    required bool useContactSettings,
  }) async {
    user = user?.copyWith(
      contentTemplate: message,
      autoRecordEvidence: autoRecordEvidence,
      notifyContacts: notifyContacts,
      notifySafetyCircle: notifySafetyCircle,
      useContactSettings: useContactSettings,
    );
    return user;
  }
}
