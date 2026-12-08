import 'dart:async';
import 'dart:convert';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/login_result.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "restores cached token as offline until backend confirms it": "[UT489-01] Initialize_RestoresCachedTokenAsOfflineUntilBackendConfirmsIt_RestoresCachedTokenAsOfflineUntilBackendConfirmsIt",
  "fresh installation with no local user stays at login even with a leftover token": "[UT487-02] Initialize_FreshInstallationWithNoLocalUserStaysAtLoginEvenWithALeftoverToken_FreshInstallationWithNoLocalUserStaysAtLoginEvenWithALeftoverToken",
  "access token becomes online only after backend session validation": "[UT493-01] ValidateOnlineSession_AccessTokenBecomesOnlineOnlyAfterBackendSessionValidation_AccessTokenBecomesOnlineOnlyAfterBackendSessionValidation",
  "backend unavailable keeps cached session offline without deleting it": "[UT493-02] ValidateOnlineSession_CachedSessionOfflineWithoutDeletingIt_KeepsCachedSessionOfflineWithoutDeletingIt",
  "exposes repository initialization failure as error state": "[UT487-01] Initialize_RepositoryInitializationFailureAsErrorState_ExposesRepositoryInitializationFailureAsErrorState",
  "restores an offline session from cached user and refresh token": "[UT490-02] RestoreOfflineSession_RestoresAnOfflineSessionFromCachedUserAndRefreshToken_RestoresAnOfflineSessionFromCachedUserAndRefreshToken",
  "does not restore an offline session without a refresh token": "[UT490-01] RestoreOfflineSession_DoesNotRestoreAnOfflineSessionWithoutARefreshToken_DoesNotRestoreAnOfflineSessionWithoutARefreshToken",
  "refresh upgrades an offline session to an online session": "[UT486-02] AttemptRefresh_RefreshUpgradesAnOfflineSessionToAnOnlineSession_RefreshUpgradesAnOfflineSessionToAnOnlineSession",
  "sign out clears the repository and provider state": "[UT491-03] SignOut_SignOutClearsTheRepositoryAndProviderState_SignOutClearsTheRepositoryAndProviderState",
  "push unlink runs before local session removal and cannot block logout": "[UT491-01] SignOut_Logout_BlockLogout",
  "updates and exposes the Safety Circle notification setting": "[UT492-01] UpdateSosSettings_AndExposesTheSafetyCircleNotificationSetting_UpdatesAndExposesTheSafetyCircleNotificationSetting",
  "token refresh preserves SOS settings saved on this device": "[UT486-03] AttemptRefresh_SOSSettingsSavedOnThisDevice_PreservesSOSSettingsSavedOnThisDevice",
  "refresh completing after logout cannot restore credentials": "[UT491-02] SignOut_RefreshCompletingAfterLogoutCannotRestoreCredentials_RefreshCompletingAfterLogoutCannotRestoreCredentials",
  "concurrent refreshes share one rotation and keep the session version": "[UT486-01] AttemptRefresh_TheSessionVersion_KeepTheSessionVersion"
};


void main() {
  const user = UserModel(
    id: 'user-1',
    fullName: 'Test User',
    email: 'test@example.com',
    phoneNumber: '0900000000',
  );

  test(reportCaseTitle('restores cached token as offline until backend confirms it', reportTitles), () async {
    final repository = _FakeSessionRepository(user: user, token: _jwt(user.id));
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);

    await provider.initialize();

    expect(provider.state, SessionState.authenticatedOffline);
    expect(provider.canUseRemoteServices, isFalse);
    expect(provider.currentUser, user);
    expect(provider.errorMessage, isNull);
  });

  test(
    reportCaseTitle('fresh installation with no local user stays at login even with a leftover token', reportTitles),
    () async {
      final provider = SessionProvider(
        _FakeSessionRepository(token: _jwt(user.id), refreshToken: 'refresh'),
      );
      addTearDown(provider.dispose);
      await provider.initialize();
      expect(provider.state, SessionState.unauthenticated);
      expect(await provider.restoreOfflineSession(), isFalse);
    },
  );
  for (final (caseId, description, token) in [
    ('UT488-03', 'MissingToken', null),
    ('UT488-02', 'MalformedToken', 'not-a-jwt'),
    ('UT488-01', 'ForeignToken', _jwt('another-user')),
  ]) {
    test(
      '[$caseId] Initialize_${description}_RejectsAuthentication',
      () async {
        final provider = SessionProvider(
          _FakeSessionRepository(
            user: user,
            token: token,
            refreshToken: 'refresh',
          ),
        );
        addTearDown(provider.dispose);
        await provider.initialize();
        expect(provider.state, SessionState.unauthenticated);
        expect(await provider.restoreOfflineSession(), isFalse);
      },
    );
  }
  test(
    reportCaseTitle('access token becomes online only after backend session validation', reportTitles),
    () async {
      final provider = SessionProvider(
        _FakeSessionRepository(
          user: user,
          token: _jwt(user.id),
          refreshToken: 'refresh',
        ),
      );
      addTearDown(provider.dispose);
      await provider.initialize();
      final auth = _ValidatingRepository();
      final pending = provider.validateOnlineSession(auth);
      await auth.started.future;
      expect(provider.canUseRemoteServices, isFalse);
      auth.validation.complete(user.id);
      expect(await pending, isTrue);
      expect(provider.state, SessionState.authenticated);
      await provider.useOfflineSession();
      expect(provider.state, SessionState.authenticatedOffline);
      expect(provider.accessToken, isNull);
    },
  );
  test(
    reportCaseTitle('backend unavailable keeps cached session offline without deleting it', reportTitles),
    () async {
      final repository = _FakeSessionRepository(
        user: user,
        token: _jwt(user.id),
        refreshToken: 'refresh',
      );
      final provider = SessionProvider(repository);
      addTearDown(provider.dispose);
      await provider.initialize();
      final auth = _ValidatingRepository();
      final pending = provider.validateOnlineSession(auth);
      final expected = expectLater(pending, throwsA(isA<AppFailure>()));
      await auth.started.future;
      auth.validation.completeError(
        const AppFailure(FailureKind.network, 'Backend unavailable'),
      );
      await expected;
      await provider.useOfflineSession();
      expect(provider.state, SessionState.authenticatedOffline);
      expect(repository.didClear, isFalse);
    },
  );
  test(reportCaseTitle('exposes repository initialization failure as error state', reportTitles), () async {
    final provider = SessionProvider(_FakeSessionRepository(shouldFail: true));
    addTearDown(provider.dispose);

    await provider.initialize();

    expect(provider.state, SessionState.error);
    expect(provider.currentUser, isNull);
    expect(provider.errorMessage, isNotEmpty);
  });

  test(
    reportCaseTitle('restores an offline session from cached user and refresh token', reportTitles),
    () async {
      final repository = _FakeSessionRepository(
        user: user,
        token: _jwt(
          user.id,
          expiresAt: DateTime.now().subtract(const Duration(minutes: 1)),
        ),
        refreshToken: 'refresh',
      );
      final provider = SessionProvider(repository);
      addTearDown(provider.dispose);

      await provider.initialize();
      expect(provider.state, SessionState.unauthenticated);

      expect(await provider.restoreOfflineSession(), isTrue);
      expect(provider.state, SessionState.authenticatedOffline);
      expect(provider.currentUser, user);
      expect(provider.accessToken, isNull);
      expect(provider.hasAuthenticatedSession, isTrue);
      expect(provider.canUseRemoteServices, isFalse);
    },
  );

  test(reportCaseTitle('does not restore an offline session without a refresh token', reportTitles), () async {
    final repository = _FakeSessionRepository(user: user, token: null);
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);

    await provider.initialize();

    expect(await provider.restoreOfflineSession(), isFalse);
    expect(provider.state, SessionState.unauthenticated);
  });

  test(reportCaseTitle('refresh upgrades an offline session to an online session', reportTitles), () async {
    final repository = _FakeSessionRepository(
      user: user,
      token: _jwt(
        user.id,
        expiresAt: DateTime.now().subtract(const Duration(minutes: 1)),
      ),
      refreshToken: 'refresh',
    );
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);
    await provider.initialize();
    await provider.restoreOfflineSession();
    final auth = _PendingRefreshRepository();

    final pending = provider.attemptRefresh(auth);
    await auth.started.future;
    auth.result.complete(
      LoginResult(
        user: user,
        accessToken: _jwt(user.id),
        refreshToken: 'rotated',
      ),
    );

    expect(await pending, isTrue);
    expect(provider.state, SessionState.authenticated);
    expect(provider.canUseRemoteServices, isTrue);
  });

  test(reportCaseTitle('sign out clears the repository and provider state', reportTitles), () async {
    final repository = _FakeSessionRepository(user: user, token: _jwt(user.id));
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);
    await provider.initialize();

    await provider.signOut();

    expect(repository.didClear, isTrue);
    expect(provider.state, SessionState.unauthenticated);
    expect(provider.currentUser, isNull);
  });

  test(reportCaseTitle('push unlink runs before local session removal and cannot block logout', reportTitles), () async {
    final repository = _FakeSessionRepository(user: user, token: _jwt(user.id));
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);
    await provider.initialize();
    var unlinkCalled = false;
    provider.beforeSignOut = () async {
      unlinkCalled = true;
      expect(repository.didClear, isFalse);
      throw StateError('offline');
    };

    await provider.signOut();

    expect(unlinkCalled, isTrue);
    expect(repository.didClear, isTrue);
    expect(provider.currentUser, isNull);
  });

  test(reportCaseTitle('updates and exposes the Safety Circle notification setting', reportTitles), () async {
    final repository = _FakeSessionRepository(user: user, token: _jwt(user.id));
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
  test(reportCaseTitle('token refresh preserves SOS settings saved on this device', reportTitles), () async {
    final savedAt = DateTime.utc(2026, 11, 13, 9);
    final localUser = user.copyWith(
      contentTemplate: 'Saved emergency message',
      autoRecordEvidence: true,
      notifyContacts: false,
      notifySafetyCircle: true,
      useContactSettings: false,
      sosSettingsUpdatedAt: savedAt,
    );
    final repository = _FakeSessionRepository(
      user: localUser,
      token: 'expired',
      refreshToken: 'refresh',
    );
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);
    await provider.initialize();
    final auth = _PendingRefreshRepository();

    final pending = provider.attemptRefresh(auth);
    await auth.started.future;
    auth.result.complete(
      LoginResult(
        user: user,
        accessToken: _jwt(user.id),
        refreshToken: 'rotated',
      ),
    );

    expect(await pending, isTrue);
    expect(provider.currentUser?.contentTemplate, 'Saved emergency message');
    expect(provider.currentUser?.autoRecordEvidence, isTrue);
    expect(provider.currentUser?.notifyContacts, isFalse);
    expect(provider.currentUser?.notifySafetyCircle, isTrue);
    expect(provider.currentUser?.useContactSettings, isFalse);
    expect(provider.currentUser?.sosSettingsUpdatedAt, savedAt);
    expect(repository.user, provider.currentUser);
  });
  test(reportCaseTitle('refresh completing after logout cannot restore credentials', reportTitles), () async {
    final repository = _FakeSessionRepository(
      user: user,
      token: 'expired',
      refreshToken: 'refresh',
    );
    final provider = SessionProvider(repository);
    addTearDown(provider.dispose);
    await provider.initialize();
    final auth = _PendingRefreshRepository();
    final pending = provider.attemptRefresh(auth);
    await auth.started.future;
    await provider.signOut();
    auth.result.complete(
      LoginResult(
        user: user,
        accessToken: _jwt(user.id),
        refreshToken: 'rotated',
      ),
    );
    expect(await pending, isFalse);
    expect(repository.token, isNull);
    expect(repository.refreshToken, isNull);
    expect(provider.state, SessionState.unauthenticated);
  });

  test(
    reportCaseTitle('concurrent refreshes share one rotation and keep the session version', reportTitles),
    () async {
      final repository = _FakeSessionRepository(
        user: user,
        token: 'expired',
        refreshToken: 'refresh',
      );
      final provider = SessionProvider(repository);
      addTearDown(provider.dispose);
      await provider.initialize();
      final version = provider.sessionVersion;
      final auth = _PendingRefreshRepository();
      final first = provider.attemptRefresh(auth);
      final second = provider.attemptRefresh(auth);
      await auth.started.future;
      auth.result.complete(
        LoginResult(
          user: user,
          accessToken: _jwt(user.id),
          refreshToken: 'rotated',
        ),
      );
      expect(await first, isTrue);
      expect(await second, isTrue);
      expect(auth.calls, 1);
      expect(repository.refreshToken, 'rotated');
      expect(provider.sessionVersion, version);
    },
  );
}

String _jwt(String subject, {DateTime? expiresAt}) => _jwtWithExpiry(
  subject,
  expiresAt ?? DateTime.now().add(const Duration(hours: 1)),
);

String _jwtWithExpiry(String subject, DateTime expiresAt) =>
    'header.${base64Url.encode(utf8.encode(jsonEncode({'sub': subject, 'exp': expiresAt.millisecondsSinceEpoch ~/ 1000})))}.signature';

class _PendingRefreshRepository implements AuthRepository {
  final started = Completer<void>();
  final result = Completer<LoginResult>();
  int calls = 0;
  @override
  Future<LoginResult> refreshToken(String token) {
    calls++;
    if (!started.isCompleted) started.complete();
    return result.future;
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class _FakeSessionRepository
    implements SessionRepository, RefreshTokenSessionRepository {
  _FakeSessionRepository({
    this.user,
    this.token,
    this.refreshToken,
    this.shouldFail = false,
  });

  UserModel? user;
  String? token;
  String? refreshToken;
  @override
  Future<String?> readRefreshToken() async => refreshToken;
  @override
  Future<void> writeRefreshToken(String value) async {
    refreshToken = value;
  }

  final bool shouldFail;
  bool didClear = false;

  @override
  Future<void> clearSession() async {
    didClear = true;
    user = null;
    token = null;
    refreshToken = null;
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

class _ValidatingRepository extends _PendingRefreshRepository
    implements AuthSessionValidator {
  final Completer<String> validation = Completer<String>();
  @override
  Future<String> validateSession() {
    if (!started.isCompleted) started.complete();
    return validation.future;
  }
}
