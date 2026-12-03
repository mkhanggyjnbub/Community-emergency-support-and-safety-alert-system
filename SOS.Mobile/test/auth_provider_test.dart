import 'dart:async';

import 'package:community_emergency_sos/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/device_login_verification.dart';
import 'package:community_emergency_sos/models/login_result.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/auth_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';

void main() {
  const user = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000099',
    fullName: 'Mobile User',
    email: 'mobile@example.test',
  );
  const loginResult = LoginResult(
    accessToken: 'access-token',
    refreshToken: 'refresh-token',
    user: user,
  );

  setUpAll(() => registerFallbackValue(user));

  for (final google in [false, true]) {
    test(
      '${google ? 'Google' : 'Password'} sign-in establishes a session after device OTP',
      () async {
        const challenge = DeviceLoginVerification(
          'account',
          'verification-proof',
        );
        final repository = _AuthRepositoryMock();
        final session = _SessionProviderMock();
        final provider = AuthProvider(
          repository: repository,
          sessionProvider: session,
        );
        addTearDown(provider.dispose);
        when(() => repository.login(user.email, 'secret')).thenThrow(challenge);
        when(() => repository.loginWithGoogle()).thenThrow(challenge);
        when(
          () => repository.sendDeviceLoginOtp(challenge),
        ).thenAnswer((_) async {});
        when(
          () => repository.completeDeviceLogin(challenge),
        ).thenAnswer((_) async => null);
        when(
          () => repository.completeDeviceLogin(challenge, '123456'),
        ).thenAnswer((_) async => loginResult);
        when(
          () => session.establishSession(
            user,
            loginResult.accessToken,
            refreshToken: loginResult.refreshToken,
          ),
        ).thenAnswer((_) async {});

        final signedIn = google
            ? await provider.loginWithGoogle()
            : await provider.login(user.email, 'secret');
        expect(signedIn, isFalse);
        expect(provider.deviceLoginVerification, same(challenge));
        await provider.completeDeviceVerification(automatic: true);
        await provider.sendDeviceLoginOtp();
        expect(provider.deviceLoginOtpSent, isTrue);
        verifyNever(
          () => session.establishSession(
            any(),
            any(),
            refreshToken: any(named: 'refreshToken'),
          ),
        );

        await provider.completeDeviceVerification(otp: '123456');
        expect(provider.deviceLoginVerification, isNull);
        verify(
          () => session.establishSession(
            user,
            loginResult.accessToken,
            refreshToken: loginResult.refreshToken,
          ),
        ).called(1);
      },
    );
  }

  test('UT058-01 login establishes the returned session', () async {
    final repository = _AuthRepositoryMock();
    final session = _SessionProviderMock();
    when(
      () => repository.login('mobile@example.test', 'secret'),
    ).thenAnswer((_) async => loginResult);
    when(
      () => session.establishSession(
        any(),
        any(),
        refreshToken: any(named: 'refreshToken'),
      ),
    ).thenAnswer((_) async {});
    final provider = AuthProvider(
      repository: repository,
      sessionProvider: session,
    );

    final result = await provider.login('mobile@example.test', 'secret');

    expect(result, isTrue);
    expect(provider.isLoading, isFalse);
    expect(provider.error, isNull);
    verify(
      () => session.establishSession(
        user,
        'access-token',
        refreshToken: 'refresh-token',
      ),
    ).called(1);
  });

  test('UT058-02 login maps AppFailure details into provider state', () async {
    final repository = _AuthRepositoryMock();
    final session = _SessionProviderMock();
    when(() => repository.login(any(), any())).thenThrow(
      const AppFailure(
        FailureKind.network,
        'Try again later.',
        retryAfterSeconds: 30,
      ),
    );
    final provider = AuthProvider(
      repository: repository,
      sessionProvider: session,
    );

    final result = await provider.login('mobile@example.test', 'secret');

    expect(result, isFalse);
    expect(provider.error, 'Try again later.');
    expect(provider.retryAfterSeconds, 30);
    verifyNever(
      () => session.establishSession(
        any(),
        any(),
        refreshToken: any(named: 'refreshToken'),
      ),
    );
  });

  test('UT058-03 login rejects a duplicate call while loading', () async {
    final repository = _AuthRepositoryMock();
    final session = _SessionProviderMock();
    final pending = Completer<LoginResult>();
    when(
      () => repository.login(any(), any()),
    ).thenAnswer((_) => pending.future);
    when(
      () => session.establishSession(
        any(),
        any(),
        refreshToken: any(named: 'refreshToken'),
      ),
    ).thenAnswer((_) async {});
    final provider = AuthProvider(
      repository: repository,
      sessionProvider: session,
    );

    final first = provider.login('mobile@example.test', 'secret');
    final duplicate = await provider.login('other@example.test', 'other');

    expect(duplicate, isFalse);
    verify(() => repository.login(any(), any())).called(1);
    pending.complete(loginResult);
    expect(await first, isTrue);
  });

  test('UT059-01 changePassword signs out after repository success', () async {
    final repository = _AuthRepositoryMock();
    final session = _SessionProviderMock();
    when(
      () => repository.changePassword('old', 'new-password', 'new-password'),
    ).thenAnswer((_) async {});
    when(() => session.signOut()).thenAnswer((_) async {});
    final provider = AuthProvider(
      repository: repository,
      sessionProvider: session,
    );

    final result = await provider.changePassword(
      'old',
      'new-password',
      'new-password',
    );

    expect(result, isTrue);
    expect(provider.error, isNull);
    verify(() => session.signOut()).called(1);
  });

  test('UT059-02 changePassword preserves session after failure', () async {
    final repository = _AuthRepositoryMock();
    final session = _SessionProviderMock();
    when(
      () => repository.changePassword(any(), any(), any()),
    ).thenThrow(const AppFailure(FailureKind.validation, 'Invalid password.'));
    final provider = AuthProvider(
      repository: repository,
      sessionProvider: session,
    );

    final result = await provider.changePassword('wrong', 'new', 'new');

    expect(result, isFalse);
    expect(provider.error, 'Invalid password.');
    verifyNever(() => session.signOut());
  });

  test(
    'UT059-03 changePassword rejects a duplicate call while loading',
    () async {
      final repository = _AuthRepositoryMock();
      final session = _SessionProviderMock();
      final pending = Completer<void>();
      when(
        () => repository.changePassword(any(), any(), any()),
      ).thenAnswer((_) => pending.future);
      when(() => session.signOut()).thenAnswer((_) async {});
      final provider = AuthProvider(
        repository: repository,
        sessionProvider: session,
      );

      final first = provider.changePassword('old', 'new', 'new');
      final duplicate = await provider.changePassword(
        'old-2',
        'new-2',
        'new-2',
      );

      expect(duplicate, isFalse);
      verify(() => repository.changePassword(any(), any(), any())).called(1);
      pending.complete();
      expect(await first, isTrue);
      verify(() => session.signOut()).called(1);
    },
  );

  test('password reset exposes email service unavailability', () async {
    final repository = _AuthRepositoryMock();
    final session = _SessionProviderMock();
    when(
      () => repository.requestPasswordReset('mobile@example.test'),
    ).thenThrow(
      const AppFailure(
        FailureKind.server,
        "We couldn't send the password reset email. Please try again shortly.",
        statusCode: 503,
        retryAfterSeconds: 60,
      ),
    );
    final provider = AuthProvider(
      repository: repository,
      sessionProvider: session,
    );

    final result = await provider.requestPasswordReset('mobile@example.test');

    expect(result, isFalse);
    expect(provider.isLoading, isFalse);
    expect(
      provider.error,
      "We couldn't send the password reset email. Please try again shortly.",
    );
    expect(provider.retryAfterSeconds, 60);
  });
}

class _AuthRepositoryMock extends Mock
    implements AuthRepository, DeviceLoginRepository {}

class _SessionProviderMock extends Mock implements SessionProvider {}
