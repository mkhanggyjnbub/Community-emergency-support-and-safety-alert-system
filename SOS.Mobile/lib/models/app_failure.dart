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
    this.retryAfterSeconds,
  });

  final FailureKind kind;
  final String message;
  final int? statusCode;
  final int? retryAfterSeconds;

  @override
  String toString() => message;
}
