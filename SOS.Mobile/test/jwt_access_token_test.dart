import 'dart:convert';

import 'package:community_emergency_sos/utils/jwt_access_token.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  const userId = '018f47a0-7b7c-7000-8000-000000000099';
  final now = DateTime.utc(2026, 10, 2, 10);

  test('UT055-01 subject returns sub from a valid JWT payload', () {
    final token = _token(userId, now.add(const Duration(minutes: 5)));

    expect(JwtAccessToken.subject(token), userId);
  });

  test('UT055-02 subject rejects malformed JWT or a missing sub', () {
    expect(JwtAccessToken.subject('not-a-jwt'), isNull);
    expect(JwtAccessToken.subject(_tokenWithoutSubject(now)), isNull);
  });

  test('UT055-03 subject rejects an empty sub at the value boundary', () {
    expect(
      JwtAccessToken.subject(_token('', now.add(const Duration(minutes: 5)))),
      isNull,
    );
  });

  test('UT056-01 activeSubject returns sub one second before expiry', () {
    final token = _token(userId, now.add(const Duration(seconds: 1)));

    expect(JwtAccessToken.activeSubject(token, now: now), userId);
  });

  test('UT056-02 activeSubject rejects a token exactly at expiry', () {
    final token = _token(userId, now);

    expect(JwtAccessToken.activeSubject(token, now: now), isNull);
  });

  test('UT056-03 activeSubject rejects a missing numeric exp', () {
    final token = _encodeToken({'sub': userId, 'exp': 'not-a-number'});

    expect(JwtAccessToken.activeSubject(token, now: now), isNull);
  });
}

String _token(String subject, DateTime expiresAt) {
  return _encodeToken({
    'sub': subject,
    'exp': expiresAt.millisecondsSinceEpoch ~/ 1000,
  });
}

String _tokenWithoutSubject(DateTime expiresAt) => _encodeToken({
  'exp': expiresAt.millisecondsSinceEpoch ~/ 1000,
});

String _encodeToken(Map<String, Object> payload) {
  String encode(Object value) =>
      base64Url.encode(utf8.encode(jsonEncode(value))).replaceAll('=', '');
  return '${encode({'alg': 'none'})}.${encode(payload)}.';
}
