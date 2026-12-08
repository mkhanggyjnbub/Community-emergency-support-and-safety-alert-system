import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "parses checkpoint expiry time": "[UT414-02] CheckpointResponseModel_ParsesCheckpointExpiryTime_ParsesCheckpointExpiryTime",
  "accepts only finite coordinates inside geographic bounds": "[UT414-01] CheckpointResponseModel_OnlyFiniteCoordinatesInsideGeographicBounds_AcceptsOnlyFiniteCoordinatesInsideGeographicBounds",
  "parses ownership and pending change moderation state": "[UT414-03] CheckpointResponseModel_ParsesOwnershipAndPendingChangeModerationState_ParsesOwnershipAndPendingChangeModerationState"
};


void main() {
  test(reportCaseTitle('parses checkpoint expiry time', reportTitles), () {
    final checkpoint = CheckpointModel.fromJson({
      'checkpointId': 'checkpoint-1',
      'checkpointName': 'Checkpoint',
      'latitude': 10.0,
      'longitude': 106.0,
      'riskLevel': 'low',
      'status': 'approved',
      'createdAt': '2026-11-01T00:00:00Z',
      'expiresAt': '2026-11-03T12:30:00Z',
      'verificationEligibleAt': '2026-11-03T10:00:00Z',
    });

    expect(checkpoint.expiresAt, DateTime.utc(2026, 11, 3, 12, 30));
    expect(
      checkpoint.isSafetyVerificationDue(DateTime.utc(2026, 11, 3, 11)),
      isTrue,
    );
    expect(
      checkpoint.isSafetyVerificationDue(DateTime.utc(2026, 11, 3, 9)),
      isFalse,
    );
  });

  test(reportCaseTitle('accepts only finite coordinates inside geographic bounds', reportTitles), () {
    CheckpointModel checkpoint(double latitude, double longitude) {
      return CheckpointModel(
        id: 'checkpoint',
        name: 'Checkpoint',
        latitude: latitude,
        longitude: longitude,
        riskLevel: 'low',
        status: 'approved',
        createdAt: DateTime.utc(2026, 10, 15),
      );
    }

    expect(checkpoint(10.77, 106.70).hasValidCoordinates, isTrue);
    expect(checkpoint(double.nan, 106.70).hasValidCoordinates, isFalse);
    expect(checkpoint(91, 106.70).hasValidCoordinates, isFalse);
    expect(checkpoint(10.77, 181).hasValidCoordinates, isFalse);
  });

  test(reportCaseTitle('parses ownership and pending change moderation state', reportTitles), () {
    final checkpoint = CheckpointModel.fromJson({
      'checkpointId': 'checkpoint-1',
      'checkpointName': 'Community checkpoint',
      'latitude': 10.77,
      'longitude': 106.70,
      'riskLevel': 'low',
      'status': 'approved',
      'createdAt': '2026-10-21T08:00:00Z',
      'updatedAt': '2026-10-21T09:00:00Z',
      'isOwnedByCurrentUser': true,
      'pendingChangeType': 'delete',
      'pendingChangeStatus': 'pending',
      'visibility': 'private',
    });

    expect(checkpoint.isOwnedByCurrentUser, isTrue);
    expect(checkpoint.pendingChangeType, 'delete');
    expect(checkpoint.pendingChangeStatus, 'pending');
    expect(checkpoint.updatedAt, DateTime.utc(2026, 10, 21, 9));
    expect(checkpoint.visibility, 'private');
  });
}
