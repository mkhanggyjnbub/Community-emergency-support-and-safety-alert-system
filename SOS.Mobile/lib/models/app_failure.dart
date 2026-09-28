enum FailureKind {
  unauthorized,
  validation,
  notFound,
  conflict,
  network,
  server,
}

class AppFailure implements Exception {
  const AppFailure(this.kind, this.message, {this.statusCode});

  final FailureKind kind;
  final String message;
  final int? statusCode;

  @override
  String toString() => message;
}
