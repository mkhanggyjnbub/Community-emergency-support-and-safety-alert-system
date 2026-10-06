import 'dart:convert';

abstract final class JwtAccessToken {
  static String? activeSubject(String token, {DateTime? now}) {
    try {
      final segments = token.split('.');
      if (segments.length != 3) return null;
      final payload = jsonDecode(
        utf8.decode(base64Url.decode(base64Url.normalize(segments[1]))),
      );
      if (payload is! Map) return null;
      final subject = payload['sub'];
      final expiresAt = payload['exp'];
      if (subject is! String || subject.isEmpty || expiresAt is! num) {
        return null;
      }
      final currentSeconds =
          (now ?? DateTime.now().toUtc()).millisecondsSinceEpoch ~/ 1000;
      return expiresAt.toInt() > currentSeconds ? subject : null;
    } on FormatException {
      return null;
    }
  }
}
