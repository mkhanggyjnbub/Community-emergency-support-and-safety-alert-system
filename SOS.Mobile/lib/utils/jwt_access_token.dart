import 'dart:convert';

abstract final class JwtAccessToken {
  static String? subject(String token) {
    final payload = _payload(token);
    final subject = payload?['sub'];
    return subject is String && subject.isNotEmpty ? subject : null;
  }

  static String? activeSubject(String token, {DateTime? now}) {
    final payload = _payload(token);
    final subject = payload?['sub'];
    final expiresAt = payload?['exp'];
    if (subject is! String || subject.isEmpty || expiresAt is! num) {
      return null;
    }
    final currentSeconds =
        (now ?? DateTime.now().toUtc()).millisecondsSinceEpoch ~/ 1000;
    return expiresAt.toInt() > currentSeconds ? subject : null;
  }

  static Map<dynamic, dynamic>? _payload(String token) {
    try {
      final segments = token.split('.');
      if (segments.length != 3) return null;
      final payload = jsonDecode(
        utf8.decode(base64Url.decode(base64Url.normalize(segments[1]))),
      );
      return payload is Map ? payload : null;
    } on FormatException {
      return null;
    }
  }
}
