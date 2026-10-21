import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('accepts only finite coordinates inside geographic bounds', () {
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

  test('parses ownership and pending change moderation state', () {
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
    });

    expect(checkpoint.isOwnedByCurrentUser, isTrue);
    expect(checkpoint.pendingChangeType, 'delete');
    expect(checkpoint.pendingChangeStatus, 'pending');
    expect(checkpoint.updatedAt, DateTime.utc(2026, 10, 21, 9));
  });
}
