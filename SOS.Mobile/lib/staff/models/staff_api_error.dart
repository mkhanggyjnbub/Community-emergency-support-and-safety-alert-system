class StaffApiError implements Exception {
  const StaffApiError(this.message, [this.status]);

  static String messageFor(Object error) => error is StaffApiError
      ? error.message
      : 'Could not complete the request. Try again.';

  final String message;
  final int? status;
}
