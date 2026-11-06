/// A display-only read was deferred for SOS or invalidated by a new session.
class BackgroundReadDeferred implements Exception {
  const BackgroundReadDeferred();
}

enum FailureKind {
  unauthorized,
  validation,
  notFound,
  conflict,
  network,
  server,
}

class AppFailure implements Exception {
  const AppFailure(
    this.kind,
    this.message, {
    this.statusCode,
    this.code,
    this.retryAfterSeconds,
  });

  final FailureKind kind;
  final String message;
  final int? statusCode;
  final String? code;
  final int? retryAfterSeconds;

  @override
  String toString() => message;
}
