import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/presentation/screens/safety_circle/safety_circle_join_failure.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "duplicate membership uses the backend conflict message": "[UT426-01] JoinFailureMessages_DuplicateMembershipUsesTheBackendConflictMessage_DuplicateMembershipUsesTheBackendConflictMessage",
  "pending request uses the backend conflict message": "[UT426-03] JoinFailureMessages_PendingRequestUsesTheBackendConflictMessage_PendingRequestUsesTheBackendConflictMessage",
  "only network failures use the reachability message": "[UT426-02] JoinFailureMessages_OnlyNetworkFailuresUseTheReachabilityMessage_OnlyNetworkFailuresUseTheReachabilityMessage"
};


void main() {
  test(reportCaseTitle('duplicate membership uses the backend conflict message', reportTitles), () {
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

  test(reportCaseTitle('pending request uses the backend conflict message', reportTitles), () {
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

  test(reportCaseTitle('only network failures use the reachability message', reportTitles), () {
    const failure = AppFailure(FailureKind.network, 'timeout');

    expect(
      safetyCircleJoinFailureMessage(failure, addMember: false),
      'Could not reach Safety Circle. Try again.',
    );
  });
}
