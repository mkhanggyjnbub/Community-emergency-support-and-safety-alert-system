import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/presentation/screens/safety_circle/safety_circle_join_failure.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('duplicate membership uses the backend conflict message', () {
    const failure = AppFailure(
      FailureKind.conflict,
      'You have already joined this Safety Circle.',
      statusCode: 409,
    );

    expect(
      safetyCircleJoinFailureMessage(failure, addMember: false),
      'You have already joined this Safety Circle.',
    );
  });

  test('pending request uses the backend conflict message', () {
    const failure = AppFailure(
      FailureKind.conflict,
      'You already have a pending request to join this Safety Circle.',
      statusCode: 409,
    );

    expect(
      safetyCircleJoinFailureMessage(failure, addMember: false),
      'You already have a pending request to join this Safety Circle.',
    );
  });

  test('only network failures use the reachability message', () {
    const failure = AppFailure(FailureKind.network, 'timeout');

    expect(
      safetyCircleJoinFailureMessage(failure, addMember: false),
      'Could not reach Safety Circle. Try again.',
    );
  });
}
