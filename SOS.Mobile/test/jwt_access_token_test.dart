import 'dart:convert';

import 'package:community_emergency_sos/utils/jwt_access_token.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  const userId = '018f47a0-7b7c-7000-8000-000000000099';
  final now = DateTime.utc(2026, 10, 2, 10);

  test('returns the subject for an unexpired JWT', () {
    final token = _token(userId, now.add(const Duration(minutes: 5)));

    expect(JwtAccessToken.activeSubject(token, now: now), userId);
  });

  test('rejects expired and malformed JWT values', () {
    final expired = _token(userId, now.subtract(const Duration(seconds: 1)));

    expect(JwtAccessToken.activeSubject(expired, now: now), isNull);
    expect(JwtAccessToken.subject(expired), userId);
    expect(JwtAccessToken.activeSubject('not-a-jwt', now: now), isNull);
    expect(JwtAccessToken.subject('not-a-jwt'), isNull);
  });
}

String _token(String subject, DateTime expiresAt) {
  String encode(Object value) =>
      base64Url.encode(utf8.encode(jsonEncode(value))).replaceAll('=', '');
  return '${encode({'alg': 'none'})}.${encode({'sub': subject, 'exp': expiresAt.millisecondsSinceEpoch ~/ 1000})}.';
}
