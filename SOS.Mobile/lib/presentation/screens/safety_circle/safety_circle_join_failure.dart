import '../../../models/app_failure.dart';

String safetyCircleJoinFailureMessage(
  Object failure, {
  required bool addMember,
}) {
  if (failure is AppFailure) {
    switch (failure.kind) {
      case FailureKind.notFound:
        return 'No active account has this connection code.';
      case FailureKind.conflict:
        final message = failure.message.trim();
        return message.isNotEmpty && message != 'Request failed.'
            ? message
            : addMember
            ? 'This is your own code or this person is already in your Safety Circle.'
            : 'You have already joined or requested to join this Safety Circle.';
      case FailureKind.validation:
        return 'The QR or code is invalid.';
      case FailureKind.network:
        return 'Could not reach Safety Circle. Try again.';
      case FailureKind.unauthorized:
      case FailureKind.server:
        final message = failure.message.trim();
        return message.isNotEmpty && message != 'Request failed.'
            ? message
            : 'Unable to complete the Safety Circle request. Try again.';
    }
  }

  return 'Unable to complete the Safety Circle request. Try again.';
}
