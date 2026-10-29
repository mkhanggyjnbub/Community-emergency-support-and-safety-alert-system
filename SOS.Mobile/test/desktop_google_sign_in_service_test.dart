import 'dart:convert';
import 'dart:io';

import 'package:crypto/crypto.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/services/desktop_google_sign_in_service.dart';

const clientId = 'test-desktop.apps.googleusercontent.com';

String idToken(String nonce, {String audience = clientId}) {
  final payload = base64Url
      .encode(utf8.encode(jsonEncode({'nonce': nonce, 'aud': audience})))
      .replaceAll('=', '');
  return 'header.$payload.signature';
}

Future<int> callback(Uri authorization, Map<String, String> query) async {
  final redirect = Uri.parse(authorization.queryParameters['redirect_uri']!);
  final client = HttpClient();
  try {
    final request = await client.getUrl(
      redirect.replace(queryParameters: query),
    );
    final response = await request.close();
    await response.drain<void>();
    return response.statusCode;
  } finally {
    client.close(force: true);
  }
}

void main() {
  test(
    'PKCE flow rejects wrong state and exchanges a valid callback once',
    () async {
      late Uri authorization;
      var launches = 0;
      var exchanges = 0;
      late String resultToken;
      final service = DesktopGoogleSignInService(
        clientId: clientId,
        clientSecret: 'test-desktop-secret',
        openBrowser: (uri) async {
          launches++;
          authorization = uri;
          expect(uri.host, 'accounts.google.com');
          expect(uri.queryParameters['scope'], 'openid email profile');
          expect(uri.queryParameters['prompt'], 'select_account');
          expect(uri.queryParameters['code_challenge_method'], 'S256');
          final redirect = Uri.parse(uri.queryParameters['redirect_uri']!);
          expect(redirect.host, '127.0.0.1');
          expect(redirect.port, greaterThan(0));
          expect(await callback(uri, {'state': 'wrong', 'code': 'bad'}), 400);
          await callback(uri, {
            'state': uri.queryParameters['state']!,
            'code': 'valid-code',
          });
          return true;
        },
        clientFactory: () => MockClient((request) async {
          exchanges++;
          expect(request.url.toString(), 'https://oauth2.googleapis.com/token');
          final body = Uri.splitQueryString(request.body);
          expect(body['code'], 'valid-code');
          expect(body['client_id'], clientId);
          expect(body['grant_type'], 'authorization_code');
          expect(
            body['redirect_uri'],
            authorization.queryParameters['redirect_uri'],
          );
          final verifier = body['code_verifier']!;
          expect(verifier.length, inInclusiveRange(43, 128));
          final challenge = base64Url
              .encode(sha256.convert(ascii.encode(verifier)).bytes)
              .replaceAll('=', '');
          expect(challenge, authorization.queryParameters['code_challenge']);
          expect(body['client_secret'], 'test-desktop-secret');
          expect(
            authorization.queryParameters.containsKey('client_secret'),
            false,
          );
          resultToken = idToken(authorization.queryParameters['nonce']!);
          return http.Response(jsonEncode({'id_token': resultToken}), 200);
        }),
      );
      final first = service.authenticate();
      final second = service.authenticate();
      expect(identical(first, second), true);
      expect(await first, resultToken);
      expect(await second, resultToken);
      expect(launches, 1);
      expect(exchanges, 1);
      final closedClient = http.Client();
      try {
        await expectLater(
          closedClient.get(
            Uri.parse(authorization.queryParameters['redirect_uri']!),
          ),
          throwsA(isA<http.ClientException>()),
        );
      } finally {
        closedClient.close();
      }
    },
  );

  test('denied consent cancels without token exchange', () async {
    final service = DesktopGoogleSignInService(
      clientId: clientId,
      clientSecret: 'test-desktop-secret',
      openBrowser: (uri) async {
        await callback(uri, {
          'state': uri.queryParameters['state']!,
          'error': 'access_denied',
        });
        return true;
      },
      clientFactory: () => throw StateError('No exchange expected'),
    );
    expect(await service.authenticate(), isNull);
  });

  for (final wrongAudience in [false, true]) {
    test(
      'rejects token with mismatched ${wrongAudience ? 'audience' : 'nonce'}',
      () async {
        late Uri authorization;
        final service = DesktopGoogleSignInService(
          clientId: clientId,
          clientSecret: 'test-desktop-secret',
          openBrowser: (uri) async {
            authorization = uri;
            await callback(uri, {
              'state': uri.queryParameters['state']!,
              'code': 'code',
            });
            return true;
          },
          clientFactory: () => MockClient(
            (_) async => http.Response(
              jsonEncode({
                'id_token': idToken(
                  wrongAudience
                      ? authorization.queryParameters['nonce']!
                      : 'wrong',
                  audience: wrongAudience ? 'other-client' : clientId,
                ),
              }),
              200,
            ),
          ),
        );
        await expectLater(service.authenticate(), throwsA(isA<AppFailure>()));
      },
    );
  }

  test(
    'timeout and unavailable browser fail and release pending state',
    () async {
      final timeout = DesktopGoogleSignInService(
        clientId: clientId,
        clientSecret: 'test-desktop-secret',
        openBrowser: (_) async => true,
        callbackTimeout: const Duration(milliseconds: 50),
      );
      await expectLater(timeout.authenticate(), throwsA(isA<AppFailure>()));
      final unavailable = DesktopGoogleSignInService(
        clientId: clientId,
        clientSecret: 'test-desktop-secret',
        openBrowser: (_) async => false,
      );
      await expectLater(unavailable.authenticate(), throwsA(isA<AppFailure>()));
      await expectLater(unavailable.authenticate(), throwsA(isA<AppFailure>()));
    },
  );

  test('missing desktop configuration does not open browser', () async {
    final service = DesktopGoogleSignInService(
      clientId: '',
      openBrowser: (_) => throw StateError('Must not launch'),
    );
    await expectLater(service.authenticate(), throwsA(isA<AppFailure>()));
  });

  test(
    'missing Desktop secret is rejected before opening the browser',
    () async {
      final service = DesktopGoogleSignInService(
        clientId: clientId,
        clientSecret: '',
        openBrowser: (_) => throw StateError('Must not launch'),
      );
      await expectLater(
        service.authenticate(),
        throwsA(
          isA<AppFailure>().having(
            (error) => error.message,
            'configuration guidance',
            contains('Import the Desktop OAuth JSON'),
          ),
        ),
      );
    },
  );

  for (final error in ['invalid_client', 'invalid_request', 'invalid_grant']) {
    test(
      'token exchange maps $error without disclosing response details',
      () async {
        final service = DesktopGoogleSignInService(
          clientId: clientId,
          clientSecret: 'test-desktop-secret',
          openBrowser: (uri) async {
            await callback(uri, {
              'state': uri.queryParameters['state']!,
              'code': 'code',
            });
            return true;
          },
          clientFactory: () => MockClient(
            (_) async => http.Response(
              jsonEncode({
                'error': error,
                'error_description':
                    'client_secret is missing. confidential-detail',
              }),
              400,
            ),
          ),
        );
        await expectLater(
          service.authenticate(),
          throwsA(
            isA<AppFailure>().having(
              (failure) => failure.message,
              'safe guidance',
              allOf(
                contains(
                  error == 'invalid_grant' ? 'expired' : 'Desktop OAuth',
                ),
                isNot(contains('confidential-detail')),
                isNot(contains('test-desktop-secret')),
              ),
            ),
          ),
        );
      },
    );
  }
}
