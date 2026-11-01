import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:math';

import 'package:crypto/crypto.dart';
import 'package:http/http.dart' as http;
import 'package:url_launcher/url_launcher.dart';

import '../config/google_auth_config.dart';
import '../models/app_failure.dart';

/// Native desktop OAuth: system browser, ephemeral loopback, PKCE and state.
/// Only the ID token is returned for signature verification by SOS.API.
class DesktopGoogleSignInService {
  DesktopGoogleSignInService({
    this.clientId = GoogleAuthConfig.desktopClientId,
    this.clientSecret = GoogleAuthConfig.desktopClientSecret,
    Future<bool> Function(Uri)? openBrowser,
    http.Client Function()? clientFactory,
    this.callbackTimeout = const Duration(minutes: 3),
  }) : _openBrowser = openBrowser ?? _launchBrowser,
       _clientFactory = clientFactory ?? http.Client.new;

  final String clientId;
  final String clientSecret;
  final Future<bool> Function(Uri) _openBrowser;
  final http.Client Function() _clientFactory;
  final Duration callbackTimeout;
  Future<String?>? _pending;

  static Future<bool> _launchBrowser(Uri uri) =>
      launchUrl(uri, mode: LaunchMode.externalApplication);

  Future<String?> authenticate() =>
      _pending ??= _authenticate().whenComplete(() {
        _pending = null;
      });

  Future<String?> _authenticate() async {
    if (clientId.isEmpty) {
      throw const AppFailure(
        FailureKind.validation,
        'Google sign-in for Windows is not configured. Configure a Desktop OAuth client ID.',
      );
    }
    if (clientSecret.isEmpty) {
      throw const AppFailure(
        FailureKind.validation,
        'Google sign-in for Windows requires the Desktop client configuration. Import the Desktop OAuth JSON and run with config/google_auth.local.json.',
      );
    }
    HttpServer? server;
    http.Client? client;
    StreamSubscription<HttpRequest>? subscription;
    try {
      final verifier = _randomValue();
      final state = _randomValue();
      final nonce = _randomValue();
      final challenge = _base64(sha256.convert(ascii.encode(verifier)).bytes);
      server = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
      final redirect = Uri.parse(
        'http://127.0.0.1:${server.port}/oauth2/callback',
      );
      final callback = Completer<String?>();
      subscription = server.listen((request) async {
        final query = request.uri.queryParameters;
        if (request.method != 'GET' || request.uri.path != redirect.path) {
          request.response.statusCode = HttpStatus.notFound;
        } else if (query['state'] != state || callback.isCompleted) {
          request.response.statusCode = HttpStatus.badRequest;
          request.response.write('Invalid or expired sign-in request.');
        } else {
          request.response.headers.contentType = ContentType.html;
          request.response.headers.set('Cache-Control', 'no-store');
          request.response.headers.set('Referrer-Policy', 'no-referrer');
          request.response.write(
            '<!doctype html><html lang="en"><title>Community SOS</title>'
            '<body><h2>Return to Community SOS</h2>'
            '<p>You can close this browser tab and return to the application.</p></body></html>',
          );
          if (query['error'] == 'access_denied') {
            callback.complete(null);
          } else if (query['error'] != null ||
              (query['code']?.isEmpty ?? true)) {
            callback.completeError(
              const AppFailure(
                FailureKind.unauthorized,
                'Google sign-in was not completed. Please try again.',
              ),
            );
          } else {
            callback.complete(query['code']);
          }
        }
        await request.response.close();
      });
      // Attach the error/timeout handler before launching the browser.
      final result = callback.future.timeout(callbackTimeout);
      final authorization =
          Uri.https('accounts.google.com', '/o/oauth2/v2/auth', {
            'client_id': clientId,
            'redirect_uri': redirect.toString(),
            'response_type': 'code',
            'scope': 'openid email profile',
            'code_challenge': challenge,
            'code_challenge_method': 'S256',
            'state': state,
            'nonce': nonce,
            'prompt': 'select_account',
          });
      // Await browser launch and callback together so callback errors are handled.
      final outcomes = await Future.wait<Object?>([
        Future<bool>.sync(() => _openBrowser(authorization))
            .then((opened) {
              if (!opened) {
                if (!callback.isCompleted) callback.complete(null);
                throw const AppFailure(
                  FailureKind.validation,
                  'Could not open the browser for Google sign-in.',
                );
              }
              return opened;
            })
            .catchError((Object error, StackTrace stack) {
              if (!callback.isCompleted) callback.complete(null);
              Error.throwWithStackTrace(error, stack);
            }),
        result,
      ], eagerError: true);
      final code = outcomes[1] as String?;
      if (code == null) return null;
      client = _clientFactory();
      final response = await client
          .post(
            Uri.https('oauth2.googleapis.com', '/token'),
            body: {
              'client_id': clientId,
              'client_secret': clientSecret,
              'code': code,
              'code_verifier': verifier,
              'redirect_uri': redirect.toString(),
              'grant_type': 'authorization_code',
            },
          )
          .timeout(const Duration(seconds: 30));
      if (response.statusCode != HttpStatus.ok) {
        throw _exchangeFailure(response);
      }
      final data = jsonDecode(response.body);
      final token = data is Map ? data['id_token'] : null;
      if (token is! String || token.isEmpty || token.length > 16384) {
        throw const FormatException();
      }
      final parts = token.split('.');
      if (parts.length != 3) throw const FormatException();
      final claims = jsonDecode(
        utf8.decode(base64Url.decode(base64Url.normalize(parts[1]))),
      );
      // These checks bind the response to this flow. SOS.API still verifies
      // signature, issuer, audience and expiry before accepting the identity.
      if (claims is! Map ||
          claims['nonce'] != nonce ||
          claims['aud'] != clientId) {
        throw const FormatException();
      }
      return token;
    } on AppFailure {
      rethrow;
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'Google sign-in timed out. Please try again.',
      );
    } on FormatException {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Google returned an invalid sign-in response. Please try again.',
      );
    } on Exception {
      throw const AppFailure(
        FailureKind.network,
        'Could not complete Google sign-in. Check your connection and try again.',
      );
    } finally {
      client?.close();
      await subscription?.cancel();
      await server?.close(force: true);
    }
  }

  static String _randomValue() {
    final random = Random.secure();
    return _base64(List<int>.generate(32, (_) => random.nextInt(256)));
  }

  static String _base64(List<int> bytes) =>
      base64Url.encode(bytes).replaceAll('=', '');

  static AppFailure _exchangeFailure(http.Response response) {
    // Never surface Google's raw response, codes, tokens or client credentials.
    Object? data;
    try {
      data = jsonDecode(response.body);
    } on FormatException {
      return const AppFailure(
        FailureKind.server,
        'Google sign-in is temporarily unavailable. Please try again.',
      );
    }
    final error = data is Map ? data['error'] : null;
    final description = data is Map ? data['error_description'] : null;
    if (error == 'invalid_client' ||
        (error == 'invalid_request' &&
            description is String &&
            description.contains('client_secret'))) {
      return const AppFailure(
        FailureKind.validation,
        'The Desktop OAuth client ID or client secret is missing or invalid. Import the matching Desktop OAuth JSON and restart the app with the local configuration.',
      );
    }
    if (error == 'invalid_grant') {
      return const AppFailure(
        FailureKind.unauthorized,
        'Google sign-in expired or was already used. Please select Google again.',
      );
    }
    return const AppFailure(
      FailureKind.unauthorized,
      'Google could not complete sign-in. Please try again.',
    );
  }
}
